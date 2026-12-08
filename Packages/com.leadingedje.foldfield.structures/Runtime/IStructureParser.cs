using System.IO;

namespace Foldfield.Structures
{
    /// <summary>
    /// Reads a coordinate file into a <see cref="Structure"/>.
    /// A later format can implement this without changing the code that draws the structure.
    /// </summary>
    public interface IStructureParser
    {
        Structure Parse(TextReader source);
    }
}
