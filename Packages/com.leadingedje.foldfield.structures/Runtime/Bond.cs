namespace Foldfield.Structures
{
    /// <summary>
    /// An undirected bond between two atoms in <see cref="Structure.Atoms"/>.
    /// The lower atom index is stored first.
    /// </summary>
    public readonly struct Bond
    {
        public Bond(int firstAtomIndex, int secondAtomIndex)
        {
            FirstAtomIndex = firstAtomIndex;
            SecondAtomIndex = secondAtomIndex;
        }

        public int FirstAtomIndex { get; }
        public int SecondAtomIndex { get; }
    }
}
