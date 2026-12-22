using System;
using System.Collections.Generic;

namespace Foldfield.Structures
{
    /// <summary>
    /// A parsed molecular structure: models, a flat atom list, bonds,
    /// and the helix and sheet ranges from the PDB header.
    /// Bond endpoints are indexes into <see cref="Atoms"/>.
    /// </summary>
    public sealed class Structure
    {
        public Structure(
            IReadOnlyList<Model> models,
            IReadOnlyList<Atom> atoms,
            IReadOnlyList<Bond> bonds)
            : this(models, atoms, bonds, new Helix[0], new SheetStrand[0])
        {
        }

        public Structure(
            IReadOnlyList<Model> models,
            IReadOnlyList<Atom> atoms,
            IReadOnlyList<Bond> bonds,
            IReadOnlyList<Helix> helices,
            IReadOnlyList<SheetStrand> sheets)
        {
            if (models == null) throw new ArgumentNullException(nameof(models));
            if (atoms == null) throw new ArgumentNullException(nameof(atoms));
            if (bonds == null) throw new ArgumentNullException(nameof(bonds));
            if (helices == null) throw new ArgumentNullException(nameof(helices));
            if (sheets == null) throw new ArgumentNullException(nameof(sheets));

            Models = models;
            Atoms = atoms;
            Bonds = bonds;
            Helices = helices;
            Sheets = sheets;
        }

        public IReadOnlyList<Model> Models { get; }
        public IReadOnlyList<Atom> Atoms { get; }
        public IReadOnlyList<Bond> Bonds { get; }
        public IReadOnlyList<Helix> Helices { get; }
        public IReadOnlyList<SheetStrand> Sheets { get; }

        public bool HasSecondaryStructure
        {
            get { return Helices.Count > 0 || Sheets.Count > 0; }
        }
    }
}
