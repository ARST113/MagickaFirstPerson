// Read-only validator for Blender's handling of native XNA triangle meshes.
using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;

internal static class ObjMeshQA
{
    private struct V { internal double X, Y, Z; }
    private static int Index(string token)
    {
        int slash = token.IndexOf('/');
        string value = slash >= 0 ? token.Substring(0, slash) : token;
        return Int32.Parse(value, CultureInfo.InvariantCulture);
    }
    private static double N(string value)
    {
        return Double.Parse(value, CultureInfo.InvariantCulture);
    }
    private static int Main(string[] args)
    {
        if (args.Length != 1 || !File.Exists(args[0])) return 2;
        var vertices = new List<V>();
        long faces = 0, repeatedIndices = 0, zeroArea = 0, tinyArea = 0;
        long lineNumber = 0;
        foreach (string raw in File.ReadLines(args[0]))
        {
            ++lineNumber;
            if (raw.StartsWith("v ", StringComparison.Ordinal))
            {
                string[] xyz = raw.Split(new char[]{' ', '\t'}, StringSplitOptions.RemoveEmptyEntries);
                if (xyz.Length < 4) throw new InvalidDataException("Bad vertex line " + lineNumber);
                V v = new V();
                v.X = N(xyz[1]); v.Y = N(xyz[2]); v.Z = N(xyz[3]);
                vertices.Add(v);
            }
            else if (raw.StartsWith("f ", StringComparison.Ordinal))
            {
                string[] toks = raw.Split(new char[]{' ', '\t'}, StringSplitOptions.RemoveEmptyEntries);
                if (toks.Length != 4) throw new InvalidDataException("Only triangle faces supported: " + lineNumber);
                int ia = Index(toks[1]) - 1, ib = Index(toks[2]) - 1, ic = Index(toks[3]) - 1;
                if (ia < 0 || ib < 0 || ic < 0 || ia >= vertices.Count ||
                    ib >= vertices.Count || ic >= vertices.Count)
                    throw new InvalidDataException("Invalid OBJ index at " + lineNumber);
                faces++;
                bool repeated = ia == ib || ia == ic || ib == ic;
                if (repeated) repeatedIndices++;
                V a = vertices[ia], b = vertices[ib], c = vertices[ic];
                double ux = b.X - a.X, uy = b.Y - a.Y, uz = b.Z - a.Z;
                double vx = c.X - a.X, vy = c.Y - a.Y, vz = c.Z - a.Z;
                double nx = uy*vz - uz*vy, ny = uz*vx - ux*vz, nz = ux*vy - uy*vx;
                double square = nx*nx + ny*ny + nz*nz;
                if (square == 0.0)
                {
                    zeroArea++;
                    if (zeroArea <= 20)
                        Console.WriteLine("ZERO_AREA line=" + lineNumber + " indices=" +
                            (ia+1) + "," + (ib+1) + "," + (ic+1) + " repeated=" + repeated);
                }
                else if (square < 1e-16)
                    tinyArea++;
            }
        }
        Console.WriteLine("VERTICES=" + vertices.Count + " FACES=" + faces +
            " REPEATED_INDICES=" + repeatedIndices + " ZERO_AREA=" + zeroArea +
            " TINY_AREA=" + tinyArea);
        return 0;
    }
}
