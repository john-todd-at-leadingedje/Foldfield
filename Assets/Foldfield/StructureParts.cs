using Foldfield.Structures;

namespace Foldfield
{
    static class StructureParts
    {
        public static StructurePart Classify(Atom atom)
        {
            if (atom == null || !atom.IsHetero)
                return StructurePart.Chain;

            return IsSolvent(atom.ResidueName) ? StructurePart.Solvent : StructurePart.Cofactor;
        }

        public static bool Matches(Atom atom, StructurePart part)
        {
            return Classify(atom) == part;
        }

        public static bool IsSolvent(string residueName)
        {
            if (string.IsNullOrEmpty(residueName))
                return false;

            switch (residueName.Trim().ToUpperInvariant())
            {
                case "HOH":
                case "WAT":
                case "H2O":
                case "DOD":
                case "SOL":
                case "TIP":
                case "TIP3":
                case "OH2":
                    return true;
                default:
                    return false;
            }
        }

        public static string Label(StructurePart part)
        {
            switch (part)
            {
                case StructurePart.Cofactor:
                    return "Cofactor";
                case StructurePart.Solvent:
                    return "Solvent";
                default:
                    return "Chain";
            }
        }

        public static string RepresentationLabel(RepresentationMode mode)
        {
            switch (mode)
            {
                case RepresentationMode.Hidden:
                    return "Hidden";
                case RepresentationMode.Surface:
                    return "Surface";
                case RepresentationMode.SecondaryStructure:
                    return "Ribbon";
                default:
                    return "Wireframe";
            }
        }
    }
}
