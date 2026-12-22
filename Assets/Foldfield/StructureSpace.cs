using Foldfield.Structures;
using UnityEngine;

namespace Foldfield
{
    /// <summary>
    /// Shared placement for every representation.
    /// PDB coordinates are right-handed. Unity is left-handed, so X is flipped.
    /// The mesh is centered on the atom centroid and scaled from angstroms to meters.
    /// </summary>
    static class StructureSpace
    {
        public const float MetersPerAngstrom = 0.01f;

        public static Vector3 Centroid(Structure structure)
        {
            var atoms = structure.Atoms;
            if (atoms.Count == 0)
                return Vector3.zero;

            var centroid = Vector3.zero;
            for (var i = 0; i < atoms.Count; i++)
                centroid += ToUnity(atoms[i].Position);

            return centroid / atoms.Count;
        }

        public static Vector3 ToUnity(Coordinates position)
        {
            return new Vector3(-position.X, position.Y, position.Z);
        }

        public static Vector3 ToLocal(Coordinates position, Vector3 centroid)
        {
            return (ToUnity(position) - centroid) * MetersPerAngstrom;
        }

        public static Vector3 ToLocal(Vector3 unityAngstrom, Vector3 centroid)
        {
            return (unityAngstrom - centroid) * MetersPerAngstrom;
        }
    }
}
