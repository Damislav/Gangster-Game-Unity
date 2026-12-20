using System.Collections.Generic;
using UnityEngine;

namespace Rossi.Gameplay
{
    /// <summary>Meshes of each baked look, loaded once and shared by the families and the crowd.</summary>
    internal sealed class Wardrobe
    {
        /// <summary>One garment or body part.</summary>
        internal struct Piece
        {
            internal string Name;
            internal int Kind;
            internal Mesh Mesh;
        }

        private readonly Dictionary<int, List<Piece>> looks = new();
        private readonly HashSet<int> complete = new();

        internal bool Has(int look) => complete.Contains(look);
        internal List<Piece> Pieces(int look) => looks[look];

        internal void Keep(int look, Piece piece)
        {
            if (!looks.TryGetValue(look, out var set)) looks[look] = set = new List<Piece>();
            set.Add(piece);
        }

        /// <summary>Mark a look as fully loaded.</summary>
        internal void Close(int look) => complete.Add(look);
    }
}
