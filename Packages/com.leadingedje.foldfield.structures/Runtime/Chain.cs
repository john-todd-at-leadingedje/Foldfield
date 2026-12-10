using System.Collections.Generic;

namespace Foldfield.Structures
{
    public sealed class Chain
    {
        public Chain(string id, IReadOnlyList<Residue> residues)
        {
            Id = id;
            Residues = residues;
        }

        public string Id { get; }
        public IReadOnlyList<Residue> Residues { get; }
    }
}
