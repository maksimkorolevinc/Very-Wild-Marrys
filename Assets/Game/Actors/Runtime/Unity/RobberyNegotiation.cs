using System.Collections.Generic;
using Actors;
using Core;
using DialogueSystem;
using Economy;
using Localization;
using Orders;
using UnityEngine;
using VContainer;

namespace Infrastructure.Unity.Actors
{
    public sealed class RobberyNegotiation : DialogueActionSource, IEncounterSpawnListener
    {
        [SerializeField] private RobberBrain leader;
        [SerializeField] private DialogueParticipant dialogue;
        [SerializeField] private GameplayCue cashCue;
        [SerializeField] private GameplayCue parcelCue;
        [SerializeField, Min(1)] private int cashDemand = 30;
        [SerializeField, Range(0f, 1f)] private float fleeChance = .35f;

        private readonly List<RobberBrain> members = new();
        private IMoneyService money;
        private WorldBoxRegistry boxes;
        private DialoguePresenter presenter;
        private IRandomSource random;
        private WorldOrderBox parcel;
        private GameplayCue offerCue;
        private Choice give;
        private Choice refuse;
        private int price;
        private bool posted;
        private bool decided;
        private bool hostile;

        [Inject]
        public void Construct(IMoneyService money, WorldBoxRegistry boxes, DialoguePresenter presenter,
            IRandomSource random)
        { this.money = money; this.boxes = boxes; this.presenter = presenter; this.random = random; }

        public void BindEncounter(IReadOnlyList<ActorRoot> actors)
        {
            if (members.Count != 0) return;
            members.Add(leader);
            foreach (var actor in actors)
            {
                var member = actor.GetComponent<RobberBrain>();
                if (member != null && member != leader) members.Add(member);
            }
            for (int slot = 0; slot < members.Count; slot++) members[slot].Join(this, slot);
        }

        internal void Tick(RobberBrain member)
        {
            if (decided) return;
            if (leader == null || leader.State == RobberBrain.Phase.Leaving)
            {
                decided = true;
                foreach (var guard in members) if (guard != null) guard.Leave(false);
                return;
            }
            if (member != leader || presenter.IsBusy || !leader.CanThreatenPlayer()) return;
            if (offerCue == null)
            {
                if (members.Exists(m => m != null && m.State == RobberBrain.Phase.Entering)) return;
                PrepareOffer();
            }

            posted = dialogue.Trigger(offerCue);
        }

        internal void Escalate()
        {
            if (decided) return;
            decided = hostile = true;
            CloseDialogue();
            foreach (var member in members) if (member != null) member.BeginFight();
        }

        internal void OnMemberDown(RobberBrain victim)
        {
            if (!hostile || random.Value01() >= fleeChance) return;
            foreach (var member in members)
            {
                if (member == null || member == victim || !member.CanFlee) continue;
                member.Leave(true);
                break;
            }
        }

        private void PrepareOffer()
        {
            float nearest = float.MaxValue;
            foreach (var box in boxes.Boxes)
            {
                if (box == null || !box.CanDeliver || !box.isActiveAndEnabled) continue;
                float distance = (box.transform.position - leader.transform.position).sqrMagnitude;
                if (distance < nearest) { parcel = box; nearest = distance; }
            }
            bool requestParcel = parcel != null && (money.Current == 0 || random.Value01() < .5f);
            if (!requestParcel) parcel = null;
            price = Mathf.Min(cashDemand, money.Current);
            offerCue = requestParcel ? parcelCue : cashCue;
            give = new Choice(this, true, requestParcel ? parcel.OrderId : (int?)null, price);
            refuse = new Choice(this, false, null, 0);
        }

        public override IEnumerable<IDialogueAction> CreateActions(GameplayCue cue)
        {
            if (decided || cue != offerCue || give == null) yield break;
            yield return give;
            yield return refuse;
        }

        private bool CanPay => offerCue == parcelCue ? parcel != null && parcel.CanDeliver && parcel.isActiveAndEnabled : money.CanAfford(price);

        private bool Pay()
        {
            if (!CanPay) return false;
            decided = true;
            bool paid = offerCue == parcelCue
                ? parcel.TryClaimDelivery() && parcel.Remove(WorldBoxRemovalReason.Consumed)
                : money.Spend(price);
            if (!paid) { decided = false; return false; }
            foreach (var member in members) if (member != null) member.Leave(false);
            return true;
        }

        private bool OwnsDialogue()
        {
            foreach (var action in presenter.Actions) if (ReferenceEquals(action, give)) return true;
            return false;
        }

        private void CloseDialogue()
        {
            if (posted && presenter != null && OwnsDialogue()) presenter.Cancel();
        }

        private void OnDisable() => CloseDialogue();

        private sealed class Choice : IDialogueAction
        {
            private readonly RobberyNegotiation owner;
            private readonly bool pay;
            private readonly int? orderId;
            private readonly int price;
            public string Label => !pay ? GameLocale.Text("Отказать", "Refuse") :
                orderId.HasValue ? GameLocale.Text("Отдать посылку", "Hand Over Parcel") :
                GameLocale.Text("Отдать деньги", "Hand Over Cash");

            public string Detail => !pay ? GameLocale.Text("Придётся отбиваться", "Prepare to fight") :
                orderId.HasValue ? GameLocale.Format("Заказ №{0}", "Order #{0}", orderId.Value) :
                price > 0 ? GameLocale.Format("−{0} из кассы", "−{0} from register", price) :
                GameLocale.Text("Касса пуста", "Register is empty");
            public DialogueActionShortcut Shortcut => pay ? DialogueActionShortcut.Continue : DialogueActionShortcut.Dismiss;
            public bool IsAvailable => owner != null && owner.isActiveAndEnabled && !owner.decided &&
                owner.leader.State == RobberBrain.Phase.Threatening && (!pay || owner.CanPay);

            public Choice(RobberyNegotiation owner, bool pay, int? orderId, int price)
            {
                this.owner = owner;
                this.pay = pay;
                this.orderId = orderId;
                this.price = price;
            }

            public bool TryExecute()
            {
                if (!IsAvailable) return false;
                if (pay) return owner.Pay();
                owner.Escalate();
                return true;
            }
        }
    }
}
