using UnityEngine;

namespace MacacaGames.ViewSystem.Tests
{
    public class SimulatedSafePadding : SafePadding
    {
        public Vector2Int size;
        public Rect area;
        protected override void ReadWindow(out Vector2Int windowSize, out Rect safeArea)
        {
            windowSize = size;
            safeArea = area;
        }
    }
}
