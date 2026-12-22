namespace Foldfield.Structures
{
    /// <summary>
    /// One strand from a PDB SHEET record.
    /// Sense is 0 for the first strand, 1 for parallel, and -1 for antiparallel.
    /// </summary>
    public sealed class SheetStrand
    {
        public SheetStrand(
            string sheetId,
            string chainId,
            int startSequenceNumber,
            char startInsertionCode,
            int endSequenceNumber,
            char endInsertionCode,
            int sense)
        {
            SheetId = sheetId ?? "";
            ChainId = chainId ?? " ";
            StartSequenceNumber = startSequenceNumber;
            StartInsertionCode = startInsertionCode;
            EndSequenceNumber = endSequenceNumber;
            EndInsertionCode = endInsertionCode;
            Sense = sense;
        }

        public string SheetId { get; }
        public string ChainId { get; }
        public int StartSequenceNumber { get; }
        public char StartInsertionCode { get; }
        public int EndSequenceNumber { get; }
        public char EndInsertionCode { get; }
        public int Sense { get; }
    }
}
