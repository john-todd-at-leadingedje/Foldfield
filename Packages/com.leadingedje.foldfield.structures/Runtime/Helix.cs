namespace Foldfield.Structures
{
    /// <summary>
    /// One helix from a PDB HELIX record.
    /// Residue numbers are the deposited sequence numbers, including insertion codes.
    /// </summary>
    public sealed class Helix
    {
        public Helix(
            string id,
            string chainId,
            int startSequenceNumber,
            char startInsertionCode,
            int endSequenceNumber,
            char endInsertionCode,
            int helixClass)
        {
            Id = id ?? "";
            ChainId = chainId ?? " ";
            StartSequenceNumber = startSequenceNumber;
            StartInsertionCode = startInsertionCode;
            EndSequenceNumber = endSequenceNumber;
            EndInsertionCode = endInsertionCode;
            HelixClass = helixClass;
        }

        public string Id { get; }
        public string ChainId { get; }
        public int StartSequenceNumber { get; }
        public char StartInsertionCode { get; }
        public int EndSequenceNumber { get; }
        public char EndInsertionCode { get; }
        public int HelixClass { get; }
    }
}
