using System.Collections.Generic;

namespace Orders
{
    /// <summary>
    /// Runtime registry физических order boxes.
    /// В отличие от GameObject.FindObjectsByType не сканирует всю сцену каждый раз.
    /// </summary>
    public sealed class WorldBoxRegistry
    {
        private readonly List<WorldOrderBox> _boxes = new();

        public IReadOnlyList<WorldOrderBox> Boxes => _boxes;
        public int Count => _boxes.Count;

        public void Register(WorldOrderBox box)
        {
            if (box != null && !_boxes.Contains(box))
                _boxes.Add(box);
        }

        public void Unregister(WorldOrderBox box)
        {
            _boxes.Remove(box);
        }

        public void Cleanup()
        {
            _boxes.RemoveAll(box => box == null);
        }

        public void Clear()
        {
            _boxes.Clear();
        }
    }
}
