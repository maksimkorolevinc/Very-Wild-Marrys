using System;
using Interaction;
using UnityEngine;
using UnityEngine.UI;

namespace GamePresentation
{
    [RequireComponent(typeof(Image))]
    public sealed class InteractionHintIcon : MonoBehaviour
    {
        [Serializable]
        private struct Variant
        {
            public InteractionAction action;
            public Sprite sprite;
        }

        [SerializeField] private Variant[] variants = Array.Empty<Variant>();

        private Image image;
        private Sprite defaultSprite;
        private InteractionAction? currentAction;

        private void Awake()
        {
            image = GetComponent<Image>();
            defaultSprite = image.sprite;
        }

        public void Show(InteractionAction action)
        {
            if (currentAction == action)
                return;

            currentAction = action;
            foreach (var variant in variants)
            {
                if (variant.action != action || variant.sprite == null)
                    continue;

                image.sprite = variant.sprite;
                return;
            }
            image.sprite = defaultSprite;
        }
    }
}
