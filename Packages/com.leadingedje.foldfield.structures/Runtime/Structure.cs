using System;
using System.Collections.Generic;

namespace Foldfield.Structures
{
    /// <summary>
    /// A parsed molecular structure: models, a flat atom list, and bonds.
    /// Bond endpoints are indexes into <see cref="Atoms"/>.
    /// </summary>
    public sealed class Structure
    {
        public Structure(IReadOnlyList<Model> models, IReadOnlyList<Atom> atoms, IReadOnlyList<Bond> bonds)
        {
            if (models == null) throw new ArgumentNullException(nameof(models));
            if (atoms == null) throw new ArgumentNullException(nameof(atoms));
            if (bonds == null) throw new ArgumentNullException(nameof(bonds));

            Models = models;
            Atoms = atoms;
            Bonds = bonds;
        }

        public IReadOnlyList<Model> Models { get; }
        public IReadOnlyList<Atom> Atoms { get; }
        public IReadOnlyList<Bond> Bonds { get; }
    }
}
