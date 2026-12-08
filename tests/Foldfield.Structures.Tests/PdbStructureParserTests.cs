using System.Globalization;
using Foldfield.Structures;
using Xunit;

namespace Foldfield.Structures.Tests;

public class PdbStructureParserTests
{
    readonly IStructureParser _parser = new PdbStructureParser();

    [Fact]
    public void Reads_a_standard_residue_and_its_component_bonds()
    {
        var structure = Parse(
            Atom(1, "N", "LYS", 'A', 1, 0, 0, 0, "N"),
            Atom(2, "CA", "LYS", 'A', 1, 1, 0, 0, "C"),
            Atom(3, "C", "LYS", 'A', 1, 2, 0, 0, "C"),
            Atom(4, "O", "LYS", 'A', 1, 2, 1, 0, "O"),
            Atom(5, "CB", "LYS", 'A', 1, 1, 1, 0, "C"),
            Atom(6, "OXT", "LYS", 'A', 1, 3, 0, 0, "O"));

        var atom = structure.Atoms[0];
        Assert.Equal(1, atom.Serial);
        Assert.Equal("N", atom.Name);
        Assert.Equal("N", atom.Element);
        Assert.Equal("A", atom.ChainId);
        Assert.Equal("LYS", atom.ResidueName);
        Assert.Equal(1, atom.ResidueSequenceNumber);
        Assert.False(atom.IsHetero);
        Assert.Equal(6, structure.Atoms.Count);
        Assert.True(HasBond(structure, "N", "CA"));
        Assert.True(HasBond(structure, "CA", "CB"));
        Assert.True(HasBond(structure, "C", "OXT"));
        Assert.False(HasBond(structure, "C", "N"));
    }

    [Fact]
    public void Keeps_blank_and_A_alternate_locations_only()
    {
        var structure = Parse(
            Atom(1, "CA", "ALA", 'A', 1, 0, 0, 0, "C", alternate: ' '),
            Atom(2, "CA", "ALA", 'A', 1, 1, 0, 0, "C", alternate: 'A'),
            Atom(3, "CA", "ALA", 'A', 1, 9, 0, 0, "C", alternate: 'B'));

        Assert.Equal(2, structure.Atoms.Count);
        Assert.Equal(' ', structure.Atoms[0].AlternateLocation);
        Assert.Equal('A', structure.Atoms[1].AlternateLocation);
    }

    [Fact]
    public void Links_the_peptide_bond_when_the_sequence_is_consecutive()
    {
        var structure = Parse(
            Atom(1, "C", "ALA", 'A', 1, 0, 0, 0, "C"),
            Atom(2, "N", "GLY", 'A', 2, 1, 0, 0, "N"));

        Assert.True(HasBond(structure, "C", "N"));
    }

    [Fact]
    public void Does_not_link_a_peptide_bond_across_a_sequence_gap_or_an_insertion_code()
    {
        var gapped = Parse(
            Atom(1, "C", "ALA", 'A', 1, 0, 0, 0, "C"),
            Atom(2, "N", "GLY", 'A', 3, 1, 0, 0, "N"));
        var inserted = Parse(
            Atom(1, "C", "ALA", 'A', 1, 0, 0, 0, "C"),
            Atom(2, "N", "GLY", 'A', 2, 1, 0, 0, "N", insertion: 'A'));

        Assert.False(HasBond(gapped, "C", "N"));
        Assert.False(HasBond(inserted, "C", "N"));
    }

    [Fact]
    public void Does_not_link_a_peptide_bond_across_chains()
    {
        var structure = Parse(
            Atom(1, "C", "ALA", 'A', 1, 0, 0, 0, "C"),
            Atom(2, "N", "GLY", 'B', 2, 1, 0, 0, "N"));

        Assert.Empty(structure.Bonds);
    }

    [Fact]
    public void Reads_an_identity_disulfide_and_skips_a_symmetry_mate()
    {
        const string identity =
            "SSBOND   1 CYS A    6    CYS A  127                          1555   1555  2.06";
        const string symmetryMate =
            "SSBOND   1 CYS A    6    CYS A  127                          2555   1555  2.06";

        var linked = Parse(
            identity,
            Atom(1, "SG", "CYS", 'A', 6, 0, 0, 0, "S"),
            Atom(2, "SG", "CYS", 'A', 127, 2, 0, 0, "S"));
        var skipped = Parse(
            symmetryMate,
            Atom(1, "SG", "CYS", 'A', 6, 0, 0, 0, "S"),
            Atom(2, "SG", "CYS", 'A', 127, 2, 0, 0, "S"));

        Assert.True(HasBond(linked, "SG", "SG"));
        Assert.Empty(skipped.Bonds);
    }

    [Fact]
    public void Leaves_water_and_unknown_residues_unbonded()
    {
        var structure = Parse(
            Atom(1, "O", "HOH", 'A', 301, 0, 0, 0, "O", hetero: true),
            Atom(2, "O", "HOH", 'A', 302, 3, 0, 0, "O", hetero: true),
            Atom(3, "C1", "BCL", 'A', 401, 0, 0, 0, "C", hetero: true),
            Atom(4, "C2", "BCL", 'A', 401, 1, 0, 0, "C", hetero: true));

        Assert.Empty(structure.Bonds);
        Assert.True(structure.Atoms[0].IsHetero);
        Assert.Equal("O", structure.Atoms[0].Element);
    }

    [Fact]
    public void Splits_models()
    {
        var structure = Parse(
            "MODEL        1",
            Atom(1, "CA", "GLY", 'A', 1, 0, 0, 0, "C"),
            "ENDMDL",
            "MODEL        2",
            Atom(1, "CA", "GLY", 'A', 1, 5, 0, 0, "C"),
            "ENDMDL");

        Assert.Equal(2, structure.Models.Count);
        Assert.Equal(1, structure.Models[0].Number);
        Assert.Equal(2, structure.Models[1].Number);
        Assert.Equal(0f, structure.Models[0].Chains[0].Residues[0].Atoms[0].Position.X);
        Assert.Equal(5f, structure.Models[1].Chains[0].Residues[0].Atoms[0].Position.X);
    }

    [Fact]
    public void Rejects_an_atom_record_without_coordinates()
    {
        var error = Assert.Throws<FormatException>(() => Parse("ATOM      1  N   LYS A   1"));
        Assert.Contains("coordinates", error.Message);
    }

    [Fact]
    public void Sample_5xuw_matches_the_deposited_atoms_bonds_and_disulfides()
    {
        var structure = ParseFile("5XUW.pdb");

        Assert.Equal(CountKeptAtoms("5XUW.pdb"), structure.Atoms.Count);
        Assert.Equal(new[] { "A", "B" }, structure.Models[0].Chains.Select(chain => chain.Id).ToArray());

        var first = structure.Atoms[0];
        Assert.Equal("N", first.Name);
        Assert.Equal("LYS", first.ResidueName);
        Assert.Equal("A", first.ChainId);
        Assert.Equal(-19.917f, first.Position.X, 3);
        Assert.Equal(-5.698f, first.Position.Y, 3);
        Assert.Equal(-30.239f, first.Position.Z, 3);

        Assert.Equal(8, structure.Bonds.Count(bond =>
            structure.Atoms[bond.FirstAtomIndex].Name == "SG" &&
            structure.Atoms[bond.SecondAtomIndex].Name == "SG"));
        Assert.DoesNotContain(structure.Bonds, bond =>
            structure.Atoms[bond.FirstAtomIndex].IsHetero ||
            structure.Atoms[bond.SecondAtomIndex].IsHetero);
        Assert.True(HasBond(structure, "A", 1, "C", "A", 2, "N"));
        Assert.All(structure.Atoms, atom => Assert.Equal(atom.Index, structure.Atoms[atom.Index].Index));
    }

    [Fact]
    public void Sample_1exr_drops_alternate_locations_other_than_A()
    {
        var structure = ParseFile("1EXR.pdb");

        Assert.Equal(CountKeptAtoms("1EXR.pdb"), structure.Atoms.Count);
        Assert.Contains(structure.Atoms, atom => atom.AlternateLocation == 'A');
        Assert.All(structure.Atoms, atom =>
            Assert.True(atom.AlternateLocation == ' ' || atom.AlternateLocation == 'A'));
    }

    [Fact]
    public void Sample_1lgh_bonds_the_protein_and_not_the_pigment()
    {
        var structure = ParseFile("1LGH.pdb");

        Assert.Equal(CountKeptAtoms("1LGH.pdb"), structure.Atoms.Count);
        Assert.Contains(structure.Bonds, bond =>
            structure.Atoms[bond.FirstAtomIndex].Name == "C" &&
            structure.Atoms[bond.SecondAtomIndex].Name == "N");

        var pigment = structure.Atoms.Where(atom => atom.ResidueName == "BCL").Select(atom => atom.Index).ToHashSet();
        Assert.NotEmpty(pigment);
        Assert.DoesNotContain(structure.Bonds, bond =>
            pigment.Contains(bond.FirstAtomIndex) || pigment.Contains(bond.SecondAtomIndex));
    }

    Structure Parse(params string[] lines)
    {
        return _parser.Parse(new StringReader(string.Join("\n", lines)));
    }

    Structure ParseFile(string fileName)
    {
        using var reader = new StreamReader(SamplePath(fileName));
        return _parser.Parse(reader);
    }

    static int CountKeptAtoms(string fileName)
    {
        var count = 0;
        foreach (var line in File.ReadLines(SamplePath(fileName)))
        {
            if (line.Length < 17) continue;
            var record = line.Substring(0, 6).Trim();
            if (record != "ATOM" && record != "HETATM") continue;
            var alternate = line[16];
            if (alternate == ' ' || alternate == 'A') count++;
        }

        return count;
    }

    static string SamplePath(string fileName)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Packages", "manifest.json")))
            dir = dir.Parent;

        if (dir == null)
            throw new DirectoryNotFoundException("Could not find the Foldfield repository from " + AppContext.BaseDirectory);

        return Path.Combine(dir.FullName, "Assets", "Foldfield", "Samples", "Structures", fileName);
    }

    static bool HasBond(Structure structure, string firstName, string secondName)
    {
        return structure.Bonds.Any(bond =>
        {
            var first = structure.Atoms[bond.FirstAtomIndex].Name;
            var second = structure.Atoms[bond.SecondAtomIndex].Name;
            return (first == firstName && second == secondName) || (first == secondName && second == firstName);
        });
    }

    static bool HasBond(
        Structure structure,
        string firstChain,
        int firstSequence,
        string firstName,
        string secondChain,
        int secondSequence,
        string secondName)
    {
        return structure.Bonds.Any(bond =>
        {
            var first = structure.Atoms[bond.FirstAtomIndex];
            var second = structure.Atoms[bond.SecondAtomIndex];
            return Matches(first, firstChain, firstSequence, firstName) && Matches(second, secondChain, secondSequence, secondName)
                || Matches(second, firstChain, firstSequence, firstName) && Matches(first, secondChain, secondSequence, secondName);
        });
    }

    static bool Matches(Atom atom, string chain, int sequence, string name)
    {
        return atom.ChainId == chain && atom.ResidueSequenceNumber == sequence && atom.Name == name;
    }

    static string Atom(
        int serial,
        string name,
        string residueName,
        char chain,
        int sequence,
        double x,
        double y,
        double z,
        string element,
        bool hetero = false,
        char alternate = ' ',
        char insertion = ' ')
    {
        var chars = new char[80];
        for (var i = 0; i < chars.Length; i++) chars[i] = ' ';

        Copy(chars, 0, hetero ? "HETATM" : "ATOM");
        Copy(chars, 6, serial.ToString(CultureInfo.InvariantCulture).PadLeft(5));
        var nameField = name.Length >= 4 ? name.Substring(0, 4) : (" " + name).PadRight(4);
        Copy(chars, 12, nameField.Substring(0, 4));
        chars[16] = alternate;
        Copy(chars, 17, residueName);
        chars[21] = chain;
        Copy(chars, 22, sequence.ToString(CultureInfo.InvariantCulture).PadLeft(4));
        chars[26] = insertion;
        Copy(chars, 30, x.ToString("0.000", CultureInfo.InvariantCulture).PadLeft(8));
        Copy(chars, 38, y.ToString("0.000", CultureInfo.InvariantCulture).PadLeft(8));
        Copy(chars, 46, z.ToString("0.000", CultureInfo.InvariantCulture).PadLeft(8));
        Copy(chars, 54, "1.00".PadLeft(6));
        Copy(chars, 60, "0.00".PadLeft(6));
        Copy(chars, 76, element.PadLeft(2));
        return new string(chars);
    }

    static void Copy(char[] destination, int start, string value)
    {
        for (var i = 0; i < value.Length && start + i < destination.Length; i++)
            destination[start + i] = value[i];
    }
}
