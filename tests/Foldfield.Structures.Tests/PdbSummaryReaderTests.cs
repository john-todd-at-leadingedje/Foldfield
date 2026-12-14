using System.IO;
using Foldfield.Structures;
using Xunit;

namespace Foldfield.Structures.Tests;

public class PdbSummaryReaderTests
{
    [Fact]
    public void Reads_the_header_fields_and_stops_before_atoms()
    {
        var summary = PdbSummaryReader.Read(new StringReader(string.Join("\n", new[]
        {
            Header("HYDROLASE", "5XUW"),
            "TITLE     CRYSTAL STRUCTURE OF LYSOZYME FROM EQUUS ASINUS",
            "COMPND    MOL_ID: 1;",
            "COMPND   2 MOLECULE: LYSOZYME C;",
            "SOURCE    MOL_ID: 1;",
            "SOURCE   2 ORGANISM_SCIENTIFIC: EQUUS ASINUS;",
            "SOURCE   3 ORGANISM_COMMON: DONKEY;",
            "EXPDTA    X-RAY DIFFRACTION",
            "REMARK   2 RESOLUTION.    1.76 ANGSTROMS.",
            "ATOM      1  N   LYS A   1       0.000   0.000   0.000  1.00  0.00           N"
        })));

        Assert.Equal("5XUW", summary.Code);
        Assert.Equal("CRYSTAL STRUCTURE OF LYSOZYME FROM EQUUS ASINUS", summary.Title);
        Assert.Equal(new[] { "LYSOZYME C" }, summary.Molecules);
        Assert.Equal("EQUUS ASINUS", summary.OrganismScientific);
        Assert.Equal("DONKEY", summary.OrganismCommon);
        Assert.Equal("X-RAY DIFFRACTION", summary.Experiment);
        Assert.Equal("1.76", summary.ResolutionAngstroms);
    }

    [Fact]
    public void Joins_a_wrapped_title_and_keeps_distinct_molecules()
    {
        var summary = PdbSummaryReader.Read(new StringReader(string.Join("\n", new[]
        {
            Header("LIGHT HARVESTING COMPLEX", "1LGH"),
            "TITLE     CRYSTAL STRUCTURE OF THE LIGHT-HARVESTING COMPLEX II",
            "TITLE    2 (B800-850) FROM RHODOSPIRILLUM MOLISCHIANUM",
            "COMPND    MOLECULE: LIGHT HARVESTING COMPLEX II;",
            "COMPND   2 MOLECULE: LIGHT HARVESTING COMPLEX II;",
            "COMPND   3 MOLECULE: BETA CHAIN;",
            "SOURCE    ORGANISM_SCIENTIFIC: PHAEOSPIRILLUM MOLISCHIANUM;",
            "SOURCE   2 ORGANISM_SCIENTIFIC: PHAEOSPIRILLUM MOLISCHIANUM;"
        })));

        Assert.Equal(
            "CRYSTAL STRUCTURE OF THE LIGHT-HARVESTING COMPLEX II (B800-850) FROM RHODOSPIRILLUM MOLISCHIANUM",
            summary.Title);
        Assert.Equal(new[] { "LIGHT HARVESTING COMPLEX II", "BETA CHAIN" }, summary.Molecules);
        Assert.Equal("PHAEOSPIRILLUM MOLISCHIANUM", summary.OrganismScientific);
        Assert.Equal("", summary.OrganismCommon);
    }

    [Fact]
    public void Leaves_resolution_empty_when_remark_2_is_not_applicable()
    {
        var summary = PdbSummaryReader.Read(new StringReader(
            "REMARK   2 RESOLUTION. NOT APPLICABLE."));

        Assert.Equal("", summary.ResolutionAngstroms);
        Assert.Equal("", summary.Code);
    }

    static string Header(string classification, string code)
    {
        var chars = new char[80];
        for (var i = 0; i < chars.Length; i++)
            chars[i] = ' ';

        Copy(chars, 0, "HEADER");
        Copy(chars, 10, classification);
        Copy(chars, 62, code);
        return new string(chars);
    }

    static void Copy(char[] destination, int start, string value)
    {
        for (var i = 0; i < value.Length && start + i < destination.Length; i++)
            destination[start + i] = value[i];
    }
}
