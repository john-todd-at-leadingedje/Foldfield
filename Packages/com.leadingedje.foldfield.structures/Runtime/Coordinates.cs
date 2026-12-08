namespace Foldfield.Structures
{
    /// <summary>
    /// A point in angstroms, the unit used by PDB coordinates.
    /// </summary>
    public readonly struct Coordinates
    {
        public Coordinates(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public float X { get; }
        public float Y { get; }
        public float Z { get; }
    }
}
