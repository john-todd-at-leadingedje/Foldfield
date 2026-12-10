namespace Foldfield.Structures
{
    /// <summary>
    /// One atom. <see cref="Index"/> is its position in <see cref="Structure.Atoms"/>.
    /// </summary>
    public sealed class Atom
    {
        public Atom(
            int index,
            int serial,
            string name,
            char alternateLocation,
            string element,
            Coordinates position,
            float occupancy,
            float temperatureFactor,
            int modelNumber,
            string chainId,
            string residueName,
            int residueSequenceNumber,
            char insertionCode,
            bool isHetero)
        {
            Index = index;
            Serial = serial;
            Name = name;
            AlternateLocation = alternateLocation;
            Element = element;
            Position = position;
            Occupancy = occupancy;
            TemperatureFactor = temperatureFactor;
            ModelNumber = modelNumber;
            ChainId = chainId;
            ResidueName = residueName;
            ResidueSequenceNumber = residueSequenceNumber;
            InsertionCode = insertionCode;
            IsHetero = isHetero;
        }

        public int Index { get; }
        public int Serial { get; }
        public string Name { get; }
        public char AlternateLocation { get; }
        public string Element { get; }
        public Coordinates Position { get; }
        public float Occupancy { get; }
        public float TemperatureFactor { get; }
        public int ModelNumber { get; }
        public string ChainId { get; }
        public string ResidueName { get; }
        public int ResidueSequenceNumber { get; }
        public char InsertionCode { get; }
        public bool IsHetero { get; }
    }
}
