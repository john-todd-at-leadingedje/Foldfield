using System.Collections.Generic;

namespace Foldfield.Structures
{
    /// <summary>
    /// A residue or heterogen group: one name, sequence number, and insertion code.
    /// </summary>
    public sealed class Residue
    {
        public Residue(
            string name,
            int sequenceNumber,
            char insertionCode,
            bool isHetero,
            IReadOnlyList<Atom> atoms)
        {
            Name = name;
            SequenceNumber = sequenceNumber;
            InsertionCode = insertionCode;
            IsHetero = isHetero;
            Atoms = atoms;
        }

        public string Name { get; }
        public int SequenceNumber { get; }
        public char InsertionCode { get; }
        public bool IsHetero { get; }
        public IReadOnlyList<Atom> Atoms { get; }
    }
}
