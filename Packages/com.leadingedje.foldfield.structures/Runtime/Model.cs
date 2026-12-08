using System.Collections.Generic;

namespace Foldfield.Structures
{
    /// <summary>
    /// One coordinate model. Crystal entries that omit MODEL records use model 1.
    /// </summary>
    public sealed class Model
    {
        public Model(int number, IReadOnlyList<Chain> chains)
        {
            Number = number;
            Chains = chains;
        }

        public int Number { get; }
        public IReadOnlyList<Chain> Chains { get; }
    }
}
