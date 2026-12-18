using System.Collections.Generic;
using Actors;
using DialogueSystem;
using Localization;
using Orders;
using UnityEngine;
using VContainer;

namespace Infrastructure.Unity.Actors
{
    public sealed class CustomerDialogueActions : DialogueActionSource
    {
        [SerializeField] private OrderCustomerBrain customer;
        [SerializeField] private GameplayCue[] serviceCues;
        [SerializeField] private LocalizedText dismissLabel = new("Послать клиента", "Send Away");
        private DismissCustomerUseCase dismissal;
        private CustomerDismissalSettings settings;
        [Inject] public void Construct(DismissCustomerUseCase dismissal, CustomerDismissalSettings settings)
        { this.dismissal = dismissal; this.settings = settings; }

        public override IEnumerable<IDialogueAction> CreateActions(GameplayCue cue)
        {
            if (customer == null || customer.Session == null || dismissal == null || serviceCues == null) yield break;
            foreach (var allowed in serviceCues)
                if (allowed != null && allowed == cue)
                {
                    yield return new DismissAction(customer, dismissal, customer.Session.SessionId,
                        dismissLabel, settings.ReputationPenalty);
                    yield break;
                }
        }

        private sealed class DismissAction : IDialogueAction
        {
            private readonly OrderCustomerBrain customer;
            private readonly DismissCustomerUseCase dismissal;
            private readonly CustomerSessionId visitId;
            private readonly LocalizedText label;
            private readonly float reputationPenalty;
            public string Label => label.Value;
            public string Detail => GameLocale.Format("−{0:0.#} репутации", "−{0:0.#} reputation", reputationPenalty);
            public DialogueActionShortcut Shortcut => DialogueActionShortcut.Dismiss;
            public bool IsAvailable => customer != null && customer.isActiveAndEnabled && !customer.MustLeave &&
                customer.Session != null && customer.Session.SessionId.Equals(visitId) && customer.IsCurrentDeskCustomer && customer.HasReachedQueueTarget;
            public DismissAction(OrderCustomerBrain customer, DismissCustomerUseCase dismissal, CustomerSessionId visitId,
                LocalizedText label, float reputationPenalty)
            {
                this.customer = customer;
                this.dismissal = dismissal;
                this.visitId = visitId;
                this.label = label;
                this.reputationPenalty = reputationPenalty;
            }
            public bool TryExecute() => IsAvailable && dismissal.Execute(visitId);
        }
    }
}
