using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Foldfield.Structures
{
    /// <summary>
    /// The short description at the top of a classic PDB file.
    /// </summary>
    public sealed class PdbSummary
    {
        public PdbSummary(
            string code,
            string title,
            IReadOnlyList<string> molecules,
            string organismScientific,
            string organismCommon,
            string experiment,
            string resolutionAngstroms)
        {
            if (code == null) throw new ArgumentNullException(nameof(code));
            if (title == null) throw new ArgumentNullException(nameof(title));
            if (molecules == null) throw new ArgumentNullException(nameof(molecules));
            if (organismScientific == null) throw new ArgumentNullException(nameof(organismScientific));
            if (organismCommon == null) throw new ArgumentNullException(nameof(organismCommon));
            if (experiment == null) throw new ArgumentNullException(nameof(experiment));
            if (resolutionAngstroms == null) throw new ArgumentNullException(nameof(resolutionAngstroms));

            Code = code;
            Title = title;
            Molecules = molecules;
            OrganismScientific = organismScientific;
            OrganismCommon = organismCommon;
            Experiment = experiment;
            ResolutionAngstroms = resolutionAngstroms;
        }

        public string Code { get; }
        public string Title { get; }
        public IReadOnlyList<string> Molecules { get; }
        public string OrganismScientific { get; }
        public string OrganismCommon { get; }
        public string Experiment { get; }
        public string ResolutionAngstroms { get; }

        public static PdbSummary Empty
        {
            get
            {
                return new PdbSummary("", "", new string[0], "", "", "", "");
            }
        }
    }

    /// <summary>
    /// Reads HEADER, TITLE, COMPND, SOURCE, EXPDTA, and REMARK 2.
    /// Stops at the first coordinate record.
    /// </summary>
    public static class PdbSummaryReader
    {
        public static PdbSummary Read(TextReader source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));

            var title = new StringBuilder();
            var compnd = new StringBuilder();
            var sourceText = new StringBuilder();
            var experiment = new StringBuilder();
            var code = "";
            var resolution = "";
            string line;
            while ((line = source.ReadLine()) != null)
            {
                if (line.Length < 6)
                    continue;

                var record = line.Substring(0, 6).Trim().ToUpperInvariant();
                if (record == "ATOM" || record == "HETATM" || record == "MODEL" || record == "END")
                    break;

                switch (record)
                {
                    case "HEADER":
                        code = Field(line, 63, 4).Trim().ToUpperInvariant();
                        break;
                    case "TITLE":
                        AppendWrapped(title, Field(line, 11, 70));
                        break;
                    case "COMPND":
                        compnd.Append(Field(line, 11, 70));
                        break;
                    case "SOURCE":
                        sourceText.Append(Field(line, 11, 70));
                        break;
                    case "EXPDTA":
                        AppendWrapped(experiment, Field(line, 11, 70));
                        break;
                    case "REMARK":
                        if (resolution.Length == 0 && Field(line, 8, 3).Trim() == "2")
                            resolution = ParseResolution(line);
                        break;
                }
            }

            return new PdbSummary(
                code,
                title.ToString(),
                Values(compnd.ToString(), "MOLECULE"),
                Join(Values(sourceText.ToString(), "ORGANISM_SCIENTIFIC")),
                Join(Values(sourceText.ToString(), "ORGANISM_COMMON")),
                experiment.ToString(),
                resolution);
        }

        static void AppendWrapped(StringBuilder builder, string chunk)
        {
            chunk = chunk.Trim();
            if (chunk.Length == 0)
                return;

            if (builder.Length > 0)
                builder.Append(' ');

            builder.Append(chunk);
        }

        static List<string> Values(string block, string key)
        {
            var found = new List<string>();
            var parts = block.Split(';');
            for (var i = 0; i < parts.Length; i++)
            {
                var part = parts[i];
                var split = part.IndexOf(':');
                if (split < 0)
                    continue;

                var name = part.Substring(0, split).Trim().ToUpperInvariant();
                if (name != key)
                    continue;

                var value = Collapse(part.Substring(split + 1));
                if (value.Length > 0)
                    found.Add(value);
            }

            return Distinct(found);
        }

        static List<string> Distinct(List<string> values)
        {
            var unique = new List<string>();
            for (var i = 0; i < values.Count; i++)
            {
                var seen = false;
                for (var j = 0; j < unique.Count; j++)
                {
                    if (string.Equals(unique[j], values[i], StringComparison.OrdinalIgnoreCase))
                    {
                        seen = true;
                        break;
                    }
                }

                if (!seen)
                    unique.Add(values[i]);
            }

            return unique;
        }

        static string Join(List<string> values)
        {
            return string.Join("; ", values.ToArray());
        }

        static string Collapse(string value)
        {
            var parts = value.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            return string.Join(" ", parts);
        }

        static string ParseResolution(string line)
        {
            var text = line.ToUpperInvariant();
            var marker = text.IndexOf("RESOLUTION.", StringComparison.Ordinal);
            if (marker < 0)
                return "";

            var rest = text.Substring(marker + "RESOLUTION.".Length);
            if (rest.IndexOf("NOT APPLICABLE", StringComparison.Ordinal) >= 0)
                return "";

            var tokens = rest.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            for (var i = 0; i < tokens.Length; i++)
            {
                double value;
                if (double.TryParse(tokens[i], NumberStyles.Float, CultureInfo.InvariantCulture, out value))
                    return tokens[i];
            }

            return "";
        }

        static string Field(string line, int column, int length)
        {
            var start = column - 1;
            if (start >= line.Length)
                return "";

            if (start + length > line.Length)
                length = line.Length - start;

            return line.Substring(start, length);
        }
    }
}
