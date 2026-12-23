using System.IO;
using Foldfield.Structures;
using NUnit.Framework;
using UnityEngine;

namespace Foldfield.Tests
{
    public sealed class RepresentationMeshTests
    {
        [Test]
        public void SurfaceMeshHasVerticesForASmallPeptide()
        {
            var structure = ParseSample("sample-ala.pdb");
            var mesh = SurfaceMesh.Build(structure, StructureSpace.Centroid(structure));

            Assert.That(mesh.vertexCount, Is.GreaterThan(0));
            Assert.That(mesh.name, Is.EqualTo("Surface"));
            Assert.That(mesh.colors, Has.Some.EqualTo(WireframeMesh.ColorForElement("N")));
            Assert.That(mesh.colors, Has.Some.EqualTo(WireframeMesh.ColorForElement("O")));
            Assert.That(mesh.colors, Has.Some.EqualTo(WireframeMesh.ColorForElement("C")));
        }

        [Test]
        public void CartoonMeshHasVerticesWhenHelixAndSheetRecordsAreMissing()
        {
            var structure = ParseSample("sample-ala.pdb");
            Assert.That(structure.HasSecondaryStructure, Is.False);

            var mesh = CartoonMesh.Build(structure, StructureSpace.Centroid(structure));
            Assert.That(mesh.vertexCount, Is.GreaterThan(0));
            Assert.That(mesh.name, Is.EqualTo("Cartoon"));
        }

        [Test]
        public void CartoonMeshReadsHelixAndSheetRecordsFromLysozyme()
        {
            var path = Path.Combine(Application.dataPath, "Foldfield/Resources/Structures/5XUW.pdb");
            var structure = new PdbStructureParser().Parse(new StringReader(File.ReadAllText(path)));
            Assert.That(structure.Helices.Count, Is.EqualTo(16));
            Assert.That(structure.Sheets.Count, Is.EqualTo(6));

            var mesh = CartoonMesh.Build(structure, StructureSpace.Centroid(structure));
            Assert.That(mesh.vertexCount, Is.GreaterThan(0));
        }

        [Test]
        public void PartsSeparateChainCofactorAndSolvent()
        {
            var structure = ParseSample("sample-het.pdb");
            Assert.That(StructureParts.Classify(AtomNamed(structure, "CA", "ALA")), Is.EqualTo(StructurePart.Chain));
            Assert.That(StructureParts.Classify(AtomNamed(structure, "CA", "CA")), Is.EqualTo(StructurePart.Cofactor));
            Assert.That(StructureParts.Classify(AtomNamed(structure, "C1", "LIG")), Is.EqualTo(StructurePart.Cofactor));
            Assert.That(StructureParts.Classify(AtomNamed(structure, "O", "HOH")), Is.EqualTo(StructurePart.Solvent));
        }

        [Test]
        public void CofactorAndSolventMeshesStayOffTheChainSurface()
        {
            var structure = ParseSample("sample-het.pdb");
            var centroid = StructureSpace.Centroid(structure);
            var chain = SurfaceMesh.Build(structure, centroid, StructurePart.Chain);
            var cofactor = SurfaceMesh.Build(structure, centroid, StructurePart.Cofactor);
            var solvent = SurfaceMesh.Build(structure, centroid, StructurePart.Solvent);
            var ligandWire = WireframeMesh.Build(structure, centroid, 0.003f, StructurePart.Cofactor);
            var waterWire = WireframeMesh.Build(structure, centroid, 0.003f, StructurePart.Solvent);

            Assert.That(chain.vertexCount, Is.GreaterThan(0));
            Assert.That(cofactor.vertexCount, Is.GreaterThan(0));
            Assert.That(solvent.vertexCount, Is.GreaterThan(0));
            Assert.That(ligandWire.vertexCount, Is.GreaterThan(0));
            Assert.That(waterWire.vertexCount, Is.GreaterThan(0));
        }

        static Structure ParseSample(string fileName)
        {
            var path = Path.Combine(Application.dataPath, "Tests/PlayMode/Structures", fileName);
            return new PdbStructureParser().Parse(new StringReader(File.ReadAllText(path)));
        }

        static Atom AtomNamed(Structure structure, string atomName, string residueName)
        {
            for (var i = 0; i < structure.Atoms.Count; i++)
            {
                var atom = structure.Atoms[i];
                if (atom.Name == atomName && atom.ResidueName == residueName)
                    return atom;
            }

            Assert.Fail(atomName + " " + residueName);
            return null;
        }
    }
}
