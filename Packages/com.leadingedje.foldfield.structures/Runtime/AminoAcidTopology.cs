using System.Collections.Generic;

namespace Foldfield.Structures
{
    /// <summary>
    /// Heavy-atom bonds for the twenty standard amino acids.
    /// Taken from the wwPDB Chemical Component Dictionary
    /// (https://files.rcsb.org/ligands/view/). Hydrogens are omitted.
    /// The C–OXT bond is included so a terminal oxygen in the file is connected.
    /// Peptide bonds and disulfides are not part of a single residue, so they are not listed here.
    /// </summary>
    public static class AminoAcidTopology
    {
        static readonly Dictionary<string, (string First, string Second)[]> BondsByResidue =
            new Dictionary<string, (string First, string Second)[]>();

        static readonly (string First, string Second)[] Empty =
            new (string First, string Second)[0];

        static AminoAcidTopology()
        {
            Add("ALA", "N-CA,CA-C,CA-CB,C-O,C-OXT");
            Add("ARG", "N-CA,CA-C,CA-CB,C-O,C-OXT,CB-CG,CG-CD,CD-NE,NE-CZ,CZ-NH1,CZ-NH2");
            Add("ASN", "N-CA,CA-C,CA-CB,C-O,C-OXT,CB-CG,CG-OD1,CG-ND2");
            Add("ASP", "N-CA,CA-C,CA-CB,C-O,C-OXT,CB-CG,CG-OD1,CG-OD2");
            Add("CYS", "N-CA,CA-C,CA-CB,C-O,C-OXT,CB-SG");
            Add("GLN", "N-CA,CA-C,CA-CB,C-O,C-OXT,CB-CG,CG-CD,CD-OE1,CD-NE2");
            Add("GLU", "N-CA,CA-C,CA-CB,C-O,C-OXT,CB-CG,CG-CD,CD-OE1,CD-OE2");
            Add("GLY", "N-CA,CA-C,C-O,C-OXT");
            Add("HIS", "N-CA,CA-C,CA-CB,C-O,C-OXT,CB-CG,CG-ND1,CG-CD2,ND1-CE1,CD2-NE2,CE1-NE2");
            Add("ILE", "N-CA,CA-C,CA-CB,C-O,C-OXT,CB-CG1,CB-CG2,CG1-CD1");
            Add("LEU", "N-CA,CA-C,CA-CB,C-O,C-OXT,CB-CG,CG-CD1,CG-CD2");
            Add("LYS", "N-CA,CA-C,CA-CB,C-O,C-OXT,CB-CG,CG-CD,CD-CE,CE-NZ");
            Add("MET", "N-CA,CA-C,CA-CB,C-O,C-OXT,CB-CG,CG-SD,SD-CE");
            Add("PHE", "N-CA,CA-C,CA-CB,C-O,C-OXT,CB-CG,CG-CD1,CG-CD2,CD1-CE1,CD2-CE2,CE1-CZ,CE2-CZ");
            Add("PRO", "N-CA,N-CD,CA-C,CA-CB,C-O,C-OXT,CB-CG,CG-CD");
            Add("SER", "N-CA,CA-C,CA-CB,C-O,C-OXT,CB-OG");
            Add("THR", "N-CA,CA-C,CA-CB,C-O,C-OXT,CB-OG1,CB-CG2");
            Add("TRP", "N-CA,CA-C,CA-CB,C-O,C-OXT,CB-CG,CG-CD1,CG-CD2,CD1-NE1,CD2-CE2,CD2-CE3,NE1-CE2,CE2-CZ2,CE3-CZ3,CZ2-CH2,CZ3-CH2");
            Add("TYR", "N-CA,CA-C,CA-CB,C-O,C-OXT,CB-CG,CG-CD1,CG-CD2,CD1-CE1,CD2-CE2,CE1-CZ,CE2-CZ,CZ-OH");
            Add("VAL", "N-CA,CA-C,CA-CB,C-O,C-OXT,CB-CG1,CB-CG2");
        }

        public static bool IsStandardResidue(string residueName)
        {
            return residueName != null && BondsByResidue.ContainsKey(residueName);
        }

        public static IReadOnlyList<(string First, string Second)> GetBonds(string residueName)
        {
            (string First, string Second)[] bonds;
            if (residueName != null && BondsByResidue.TryGetValue(residueName, out bonds))
                return bonds;
            return Empty;
        }

        static void Add(string residueName, string bondList)
        {
            var parts = bondList.Split(',');
            var bonds = new (string First, string Second)[parts.Length];
            for (var i = 0; i < parts.Length; i++)
            {
                var side = parts[i].Split('-');
                bonds[i] = (side[0], side[1]);
            }

            BondsByResidue.Add(residueName, bonds);
        }
    }
}
