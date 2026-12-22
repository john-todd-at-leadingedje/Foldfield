using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace Foldfield.Structures
{
    /// <summary>
    /// Reads a classic PDB file.
    /// Atoms with an alternate-location code other than blank or A are left out.
    /// Bonds inside the twenty standard amino acids come from <see cref="AminoAcidTopology"/>.
    /// A peptide bond is added from C to N when the next residue in the same chain
    /// has the same insertion code and a sequence number one higher.
    /// Disulfides come from SSBOND records whose symmetry operators are identity.
    /// HELIX and SHEET ranges are kept for the cartoon representation.
    /// </summary>
    public sealed class PdbStructureParser : IStructureParser
    {
        public Structure Parse(TextReader source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));

            var disulfides = new List<DisulfideRecord>();
            var helices = new List<Helix>();
            var sheets = new List<SheetStrand>();
            var models = new List<ModelBuilder>();
            ModelBuilder current = null;
            string line;
            while ((line = source.ReadLine()) != null)
            {
                if (line.Length < 6) continue;

                var record = line.Substring(0, 6).Trim().ToUpperInvariant();
                switch (record)
                {
                    case "ATOM":
                    case "HETATM":
                        if (current == null)
                            current = BeginModel(models, models.Count == 0 ? 1 : models[models.Count - 1].Number + 1);
                        AddAtom(current, line, record == "HETATM");
                        break;
                    case "SSBOND":
                        disulfides.Add(ParseDisulfide(line));
                        break;
                    case "HELIX":
                        Helix helix;
                        if (TryParseHelix(line, out helix))
                            helices.Add(helix);
                        break;
                    case "SHEET":
                        SheetStrand strand;
                        if (TryParseSheet(line, out strand))
                            sheets.Add(strand);
                        break;
                    case "MODEL":
                        current = BeginModel(models, ParseModelNumber(line, models.Count + 1));
                        break;
                    case "ENDMDL":
                        current = null;
                        break;
                    case "END":
                        return Build(models, disulfides, helices, sheets);
                }
            }

            return Build(models, disulfides, helices, sheets);
        }

        static ModelBuilder BeginModel(List<ModelBuilder> models, int number)
        {
            var model = new ModelBuilder(number);
            models.Add(model);
            return model;
        }

        static void AddAtom(ModelBuilder model, string line, bool isHetero)
        {
            if (line.Length < 54)
                throw new FormatException("PDB atom record is missing coordinates: " + line.Trim());

            var alternate = Field(line, 17, 1);
            var alternateCode = alternate.Length == 0 ? ' ' : alternate[0];
            if (alternateCode != ' ' && alternateCode != 'A')
                return;

            var nameField = Field(line, 13, 4);
            var name = nameField.Trim().ToUpperInvariant();
            var residueName = Field(line, 18, 3).Trim().ToUpperInvariant();
            var chainField = Field(line, 22, 1);
            var chainId = chainField.Length == 0 ? " " : chainField;
            var sequenceNumber = ParseInt(line, 23, 4, "residue sequence number");
            var insertionField = Field(line, 27, 1);
            var insertionCode = insertionField.Length == 0 ? ' ' : insertionField[0];
            var serial = ParseInt(line, 7, 5, "atom serial");
            var x = ParseFloat(line, 31, 8, "x");
            var y = ParseFloat(line, 39, 8, "y");
            var z = ParseFloat(line, 47, 8, "z");
            var occupancy = ParseOptionalFloat(line, 55, 6, 1f, "occupancy");
            var temperature = ParseOptionalFloat(line, 61, 6, 0f, "temperature factor");
            var element = ParseElement(line, nameField);

            model.AddAtom(
                serial,
                name,
                alternateCode,
                element,
                new Coordinates(x, y, z),
                occupancy,
                temperature,
                chainId,
                residueName,
                sequenceNumber,
                insertionCode,
                isHetero);
        }

        static DisulfideRecord ParseDisulfide(string line)
        {
            var firstChain = Field(line, 16, 1);
            var secondChain = Field(line, 30, 1);
            return new DisulfideRecord(
                firstChain.Length == 0 ? " " : firstChain,
                ParseInt(line, 18, 4, "SSBOND residue 1"),
                Character(line, 22),
                secondChain.Length == 0 ? " " : secondChain,
                ParseInt(line, 32, 4, "SSBOND residue 2"),
                Character(line, 36),
                IsIdentitySymmetry(Field(line, 60, 6)),
                IsIdentitySymmetry(Field(line, 67, 6)));
        }

        static bool IsIdentitySymmetry(string symmetry)
        {
            var trimmed = symmetry.Trim();
            return trimmed.Length == 0 || trimmed == "1555";
        }

        static bool TryParseHelix(string line, out Helix helix)
        {
            helix = null;
            int start;
            int end;
            if (!TryParseInt(line, 22, 4, out start) || !TryParseInt(line, 34, 4, out end))
                return false;

            var chain = Field(line, 20, 1);
            var helixClass = 1;
            int parsedClass;
            if (TryParseInt(line, 39, 2, out parsedClass))
                helixClass = parsedClass;

            helix = new Helix(
                Field(line, 12, 3).Trim(),
                chain.Length == 0 ? " " : chain,
                start,
                Character(line, 26),
                end,
                Character(line, 38),
                helixClass);
            return true;
        }

        static bool TryParseSheet(string line, out SheetStrand strand)
        {
            strand = null;
            int start;
            int end;
            if (!TryParseInt(line, 23, 4, out start) || !TryParseInt(line, 34, 4, out end))
                return false;

            var chain = Field(line, 22, 1);
            var sense = 0;
            int parsedSense;
            if (TryParseInt(line, 39, 2, out parsedSense))
                sense = parsedSense;

            strand = new SheetStrand(
                Field(line, 12, 3).Trim(),
                chain.Length == 0 ? " " : chain,
                start,
                Character(line, 27),
                end,
                Character(line, 38),
                sense);
            return true;
        }

        static bool TryParseInt(string line, int column, int length, out int value)
        {
            var text = Field(line, column, length).Trim();
            return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }

        static int ParseModelNumber(string line, int fallback)
        {
            var text = Field(line, 11, 4).Trim();
            if (text.Length == 0) return fallback;
            int number;
            if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out number))
                throw new FormatException("Could not read the MODEL number from PDB line: " + line.Trim());
            return number;
        }

        static Structure Build(
            List<ModelBuilder> models,
            List<DisulfideRecord> disulfides,
            List<Helix> helices,
            List<SheetStrand> sheets)
        {
            var atoms = new List<Atom>();
            var builtModels = new List<Model>();
            for (var i = 0; i < models.Count; i++)
            {
                var built = models[i].Build(atoms);
                if (built != null)
                    builtModels.Add(built);
            }

            var bonds = AssignBonds(builtModels, disulfides);
            return new Structure(builtModels, atoms, bonds, helices, sheets);
        }

        static List<Bond> AssignBonds(List<Model> models, List<DisulfideRecord> disulfides)
        {
            var set = new BondSet();
            for (var modelIndex = 0; modelIndex < models.Count; modelIndex++)
            {
                var model = models[modelIndex];
                for (var chainIndex = 0; chainIndex < model.Chains.Count; chainIndex++)
                {
                    var chain = model.Chains[chainIndex];
                    Residue previous = null;
                    for (var residueIndex = 0; residueIndex < chain.Residues.Count; residueIndex++)
                    {
                        var residue = chain.Residues[residueIndex];
                        AddTemplateBonds(residue, set);
                        if (!AminoAcidTopology.IsStandardResidue(residue.Name))
                            continue;

                        if (previous != null
                            && previous.InsertionCode == residue.InsertionCode
                            && residue.SequenceNumber == previous.SequenceNumber + 1)
                        {
                            AddNamedBond(previous, "C", residue, "N", set);
                        }

                        previous = residue;
                    }
                }

                for (var bondIndex = 0; bondIndex < disulfides.Count; bondIndex++)
                {
                    var disulfide = disulfides[bondIndex];
                    if (!disulfide.FirstIsIdentity || !disulfide.SecondIsIdentity)
                        continue;

                    var first = FindAtom(model, disulfide.FirstChainId, disulfide.FirstSequenceNumber, disulfide.FirstInsertionCode, "SG");
                    var second = FindAtom(model, disulfide.SecondChainId, disulfide.SecondSequenceNumber, disulfide.SecondInsertionCode, "SG");
                    if (first != null && second != null)
                        set.Add(first.Index, second.Index);
                }
            }

            return set.ToList();
        }

        static void AddTemplateBonds(Residue residue, BondSet bonds)
        {
            var pairs = AminoAcidTopology.GetBonds(residue.Name);
            for (var i = 0; i < pairs.Count; i++)
                AddNamedBond(residue, pairs[i].First, residue, pairs[i].Second, bonds);
        }

        static void AddNamedBond(Residue firstResidue, string firstName, Residue secondResidue, string secondName, BondSet bonds)
        {
            var first = FindAtom(firstResidue, firstName);
            var second = FindAtom(secondResidue, secondName);
            if (first != null && second != null)
                bonds.Add(first.Index, second.Index);
        }

        static Atom FindAtom(Residue residue, string name)
        {
            var atoms = residue.Atoms;
            for (var i = 0; i < atoms.Count; i++)
            {
                if (atoms[i].Name == name)
                    return atoms[i];
            }

            return null;
        }

        static Atom FindAtom(Model model, string chainId, int sequenceNumber, char insertionCode, string name)
        {
            var chains = model.Chains;
            for (var chainIndex = 0; chainIndex < chains.Count; chainIndex++)
            {
                var chain = chains[chainIndex];
                if (chain.Id != chainId) continue;

                var residues = chain.Residues;
                for (var residueIndex = 0; residueIndex < residues.Count; residueIndex++)
                {
                    var residue = residues[residueIndex];
                    if (residue.SequenceNumber != sequenceNumber || residue.InsertionCode != insertionCode)
                        continue;

                    var atom = FindAtom(residue, name);
                    if (atom != null)
                        return atom;
                }
            }

            return null;
        }

        static string ParseElement(string line, string nameField)
        {
            var element = Field(line, 77, 2).Trim();
            if (element.Length > 0)
                return element.ToUpperInvariant();

            if (nameField.Length == 0)
                return "";

            var padded = nameField.PadRight(2);
            return padded.Substring(0, 2).Trim().ToUpperInvariant();
        }

        static int ParseInt(string line, int column, int length, string fieldName)
        {
            var text = Field(line, column, length).Trim();
            int value;
            if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
                throw new FormatException("Could not read " + fieldName + " from PDB line: " + line.Trim());
            return value;
        }

        static float ParseFloat(string line, int column, int length, string fieldName)
        {
            return ParseOptionalFloat(line, column, length, float.NaN, fieldName);
        }

        static float ParseOptionalFloat(string line, int column, int length, float fallback, string fieldName)
        {
            var text = Field(line, column, length).Trim();
            if (text.Length == 0)
            {
                if (float.IsNaN(fallback))
                    throw new FormatException("Could not read " + fieldName + " from PDB line: " + line.Trim());
                return fallback;
            }

            float value;
            if (!float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
                throw new FormatException("Could not read " + fieldName + " from PDB line: " + line.Trim());
            return value;
        }

        static char Character(string line, int column)
        {
            var text = Field(line, column, 1);
            return text.Length == 0 ? ' ' : text[0];
        }

        static string Field(string line, int column, int length)
        {
            var start = column - 1;
            if (start >= line.Length) return "";
            if (start + length > line.Length) length = line.Length - start;
            return line.Substring(start, length);
        }

        sealed class ModelBuilder
        {
            readonly List<ChainBuilder> _chains = new List<ChainBuilder>();
            readonly Dictionary<string, ChainBuilder> _chainsById = new Dictionary<string, ChainBuilder>();
            readonly Dictionary<string, ResidueBuilder> _residues = new Dictionary<string, ResidueBuilder>();

            public ModelBuilder(int number)
            {
                Number = number;
            }

            public int Number { get; }

            public void AddAtom(
                int serial,
                string name,
                char alternateLocation,
                string element,
                Coordinates position,
                float occupancy,
                float temperatureFactor,
                string chainId,
                string residueName,
                int sequenceNumber,
                char insertionCode,
                bool isHetero)
            {
                ChainBuilder chain;
                if (!_chainsById.TryGetValue(chainId, out chain))
                {
                    chain = new ChainBuilder(chainId);
                    _chainsById.Add(chainId, chain);
                    _chains.Add(chain);
                }

                var key = chainId + "|" + sequenceNumber.ToString(CultureInfo.InvariantCulture) + "|" + insertionCode + "|" + residueName + "|" + (isHetero ? "H" : "A");
                ResidueBuilder residue;
                if (!_residues.TryGetValue(key, out residue))
                {
                    residue = new ResidueBuilder(residueName, sequenceNumber, insertionCode, isHetero);
                    _residues.Add(key, residue);
                    chain.Residues.Add(residue);
                }

                residue.Drafts.Add(new AtomDraft(
                    serial, name, alternateLocation, element, position, occupancy, temperatureFactor));
            }

            public Model Build(List<Atom> atoms)
            {
                if (_chains.Count == 0) return null;

                var chains = new List<Chain>(_chains.Count);
                for (var chainIndex = 0; chainIndex < _chains.Count; chainIndex++)
                {
                    var sourceChain = _chains[chainIndex];
                    var residues = new List<Residue>(sourceChain.Residues.Count);
                    for (var residueIndex = 0; residueIndex < sourceChain.Residues.Count; residueIndex++)
                    {
                        var sourceResidue = sourceChain.Residues[residueIndex];
                        var residueAtoms = new List<Atom>(sourceResidue.Drafts.Count);
                        for (var atomIndex = 0; atomIndex < sourceResidue.Drafts.Count; atomIndex++)
                        {
                            var draft = sourceResidue.Drafts[atomIndex];
                            var atom = new Atom(
                                atoms.Count,
                                draft.Serial,
                                draft.Name,
                                draft.AlternateLocation,
                                draft.Element,
                                draft.Position,
                                draft.Occupancy,
                                draft.TemperatureFactor,
                                Number,
                                sourceChain.Id,
                                sourceResidue.Name,
                                sourceResidue.SequenceNumber,
                                sourceResidue.InsertionCode,
                                sourceResidue.IsHetero);
                            atoms.Add(atom);
                            residueAtoms.Add(atom);
                        }

                        residues.Add(new Residue(
                            sourceResidue.Name,
                            sourceResidue.SequenceNumber,
                            sourceResidue.InsertionCode,
                            sourceResidue.IsHetero,
                            residueAtoms));
                    }

                    chains.Add(new Chain(sourceChain.Id, residues));
                }

                return new Model(Number, chains);
            }
        }

        sealed class ChainBuilder
        {
            public ChainBuilder(string id)
            {
                Id = id;
                Residues = new List<ResidueBuilder>();
            }

            public string Id { get; }
            public List<ResidueBuilder> Residues { get; }
        }

        sealed class ResidueBuilder
        {
            public ResidueBuilder(string name, int sequenceNumber, char insertionCode, bool isHetero)
            {
                Name = name;
                SequenceNumber = sequenceNumber;
                InsertionCode = insertionCode;
                IsHetero = isHetero;
                Drafts = new List<AtomDraft>();
            }

            public string Name { get; }
            public int SequenceNumber { get; }
            public char InsertionCode { get; }
            public bool IsHetero { get; }
            public List<AtomDraft> Drafts { get; }
        }

        readonly struct AtomDraft
        {
            public AtomDraft(
                int serial,
                string name,
                char alternateLocation,
                string element,
                Coordinates position,
                float occupancy,
                float temperatureFactor)
            {
                Serial = serial;
                Name = name;
                AlternateLocation = alternateLocation;
                Element = element;
                Position = position;
                Occupancy = occupancy;
                TemperatureFactor = temperatureFactor;
            }

            public int Serial { get; }
            public string Name { get; }
            public char AlternateLocation { get; }
            public string Element { get; }
            public Coordinates Position { get; }
            public float Occupancy { get; }
            public float TemperatureFactor { get; }
        }

        readonly struct DisulfideRecord
        {
            public DisulfideRecord(
                string firstChainId,
                int firstSequenceNumber,
                char firstInsertionCode,
                string secondChainId,
                int secondSequenceNumber,
                char secondInsertionCode,
                bool firstIsIdentity,
                bool secondIsIdentity)
            {
                FirstChainId = firstChainId;
                FirstSequenceNumber = firstSequenceNumber;
                FirstInsertionCode = firstInsertionCode;
                SecondChainId = secondChainId;
                SecondSequenceNumber = secondSequenceNumber;
                SecondInsertionCode = secondInsertionCode;
                FirstIsIdentity = firstIsIdentity;
                SecondIsIdentity = secondIsIdentity;
            }

            public string FirstChainId { get; }
            public int FirstSequenceNumber { get; }
            public char FirstInsertionCode { get; }
            public string SecondChainId { get; }
            public int SecondSequenceNumber { get; }
            public char SecondInsertionCode { get; }
            public bool FirstIsIdentity { get; }
            public bool SecondIsIdentity { get; }
        }

        sealed class BondSet
        {
            readonly HashSet<long> _keys = new HashSet<long>();
            readonly List<Bond> _bonds = new List<Bond>();

            public void Add(int first, int second)
            {
                if (first == second) return;

                var low = first < second ? first : second;
                var high = first < second ? second : first;
                var key = ((long)low << 32) | (uint)high;
                if (_keys.Add(key))
                    _bonds.Add(new Bond(low, high));
            }

            public List<Bond> ToList()
            {
                return _bonds;
            }
        }
    }
}
