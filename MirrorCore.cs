// Forza Horizon 6 mirror builder. Reads the player's own game files, writes new loose files, never edits an original.
using System; using System.Collections.Generic; using System.IO; using System.IO.Compression; using System.Linq; using System.Text; using System.Text.RegularExpressions; using System.Globalization; using System.Threading; using System.Threading.Tasks; using System.Security.Cryptography;
namespace RealMirrors {
public struct V3 {
    public double X, Y, Z; public V3(double x, double y, double z) { X = x; Y = y; Z = z; }
    public static V3 operator +(V3 a, V3 b) { return new V3(a.X + b.X, a.Y + b.Y, a.Z + b.Z); }
    public static V3 operator -(V3 a, V3 b) { return new V3(a.X - b.X, a.Y - b.Y, a.Z - b.Z); }
    public static V3 operator *(V3 a, double k) { return new V3(a.X * k, a.Y * k, a.Z * k); }
    public double Dot(V3 b) { return X * b.X + Y * b.Y + Z * b.Z; }
    public V3 Cross(V3 b) { return new V3(Y * b.Z - Z * b.Y, Z * b.X - X * b.Z, X * b.Y - Y * b.X); }
    public double Len { get { return Math.Sqrt(Dot(this)); } }
    public V3 Unit { get { double l = Len; return l < 1e-12 ? this : this * (1 / l); } }
}
public class Blob { public string Tag; public int Entry, Off, Size; public Dictionary<string, byte[]> Meta = new Dictionary<string, byte[]>(); public int Id { get { return Meta.ContainsKey("Id  ") ? BitConverter.ToInt32(Meta["Id  "], 0) : -1; } } }
public static class Bundle {
    static string Tag(byte[] b, int o) { return new string(new[] { (char)b[o + 3], (char)b[o + 2], (char)b[o + 1], (char)b[o] }); }
    public static List<Blob> Read(byte[] b) {
        if (b.Length < 20 || Tag(b, 0) != "Grub") throw new InvalidDataException("not a ForzaTech bundle");
        int n = BitConverter.ToInt32(b, 16); var r = new List<Blob>();
        for (int k = 0; k < n; k++) {
            int o = 20 + 24 * k; var x = new Blob { Tag = Tag(b, o), Entry = o, Off = BitConverter.ToInt32(b, o + 12), Size = BitConverter.ToInt32(b, o + 16) };
            int mc = BitConverter.ToUInt16(b, o + 6), mo = BitConverter.ToInt32(b, o + 8);
            for (int j = 0; j < mc; j++) { int q = mo + 8 * j; int len = BitConverter.ToUInt16(b, q + 4) >> 4; var d = new byte[len]; Array.Copy(b, q + BitConverter.ToUInt16(b, q + 6), d, 0, len); x.Meta[Tag(b, q)] = d; }
            r.Add(x);
        }
        return r;
    }
    // Same bundle with one blob's bytes replaced; everything after it moves, 4-byte aligned like the originals.
    public static byte[] Replace(byte[] b, Func<Blob, bool> which, byte[] data) {
        var B = Read(b); var t = B.Single(which); int pad = (4 - (t.Off + data.Length) % 4) % 4, end = t.Off + t.Size, old = (4 - end % 4) % 4; bool last = B.All(x => x.Off <= t.Off);
        int tail = last ? b.Length : end + old; var m = new MemoryStream(); m.Write(b, 0, t.Off); m.Write(data, 0, data.Length);
        int delta; if (last) { delta = data.Length - t.Size; m.Write(b, end, b.Length - end); } else { m.Write(new byte[pad], 0, pad); delta = data.Length + pad - t.Size - old; m.Write(b, tail, b.Length - tail); }
        var r = m.ToArray(); Put(r, 12, r.Length); Put(r, t.Entry + 16, data.Length); Put(r, t.Entry + 20, data.Length);
        foreach (var x in B) if (x.Off > t.Off) Put(r, x.Entry + 12, x.Off + delta);
        return r;
    }
    // Inserts whole records: each one is a copy of an existing record (name tags included) with new contents. Rebuilding an untouched file this way gives the same bytes.
    public class Extra { public int After; public byte[] Data; public Dictionary<string, byte[]> Meta; }
    public static byte[] Insert(byte[] b, List<Extra> add) {
        int n = BitConverter.ToInt32(b, 16); var list = new List<Tuple<int, Extra>>(); for (int k = 0; k < n; k++) { list.Add(Tuple.Create(k, (Extra)null)); foreach (var x in add.Where(q => q.After == k)) list.Add(Tuple.Create(k, x)); }
        var entries = new MemoryStream(); var meta = new MemoryStream(); var data = new MemoryStream(); int metaAt = 20 + 24 * list.Count; var places = new List<int[]>();
        foreach (var it in list) {
            int o = 20 + 24 * it.Item1, mc = BitConverter.ToUInt16(b, o + 6), mo = BitConverter.ToInt32(b, o + 8), at = metaAt + (int)meta.Position; var head = new MemoryStream(); var body = new MemoryStream();
            for (int j = 0; j < mc; j++) { int q = mo + 8 * j, l = BitConverter.ToUInt16(b, q + 4), from = q + BitConverter.ToUInt16(b, q + 6); byte[] v; if (it.Item2 == null || !it.Item2.Meta.TryGetValue(Tag(b, q), out v)) { v = new byte[l >> 4]; Array.Copy(b, from, v, 0, v.Length); }
                head.Write(b, q, 4); head.Write(BitConverter.GetBytes((ushort)(v.Length << 4 | (l & 15))), 0, 2); head.Write(BitConverter.GetBytes((ushort)(8 * (mc - j) + body.Position)), 0, 2); body.Write(v, 0, v.Length); }
            head.WriteTo(meta); body.WriteTo(meta); while (data.Position % 4 != 0) data.WriteByte(0); int size = it.Item2 == null ? BitConverter.ToInt32(b, o + 16) : it.Item2.Data.Length; places.Add(new[] { o, at, (int)data.Position, size, it.Item2 == null ? BitConverter.ToInt32(b, o + 20) : size });
            if (it.Item2 == null) data.Write(b, BitConverter.ToInt32(b, o + 12), size); else data.Write(it.Item2.Data, 0, size); }
        while ((metaAt + meta.Position) % 4 != 0) meta.WriteByte(0); while (data.Position % 4 != 0) data.WriteByte(0); int start = metaAt + (int)meta.Position;
        foreach (var p in places) { entries.Write(b, p[0], 8); foreach (int v in new[] { p[1], start + p[2], p[3], p[4] }) entries.Write(BitConverter.GetBytes(v), 0, 4); }
        var r = new byte[start + data.Position]; Array.Copy(b, 0, r, 0, 20); Put(r, 8, start); Put(r, 12, r.Length); Put(r, 16, list.Count); entries.ToArray().CopyTo(r, 20); meta.ToArray().CopyTo(r, metaAt); data.ToArray().CopyTo(r, start); return r;
    }
    public static void Put(byte[] b, int o, int v) { Array.Copy(BitConverter.GetBytes(v), 0, b, o, 4); }
}
public static class Material {
    static uint Crc(string s) { return Crc(Encoding.ASCII.GetBytes(s)); }
    public static uint Crc(IEnumerable<byte> s) { uint c = 0xffffffff; foreach (byte x in s) { c ^= x; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? (c >> 1) ^ 0xEDB88320 : c >> 1; } return ~c; }
    static byte[] Hex(string h) { return Enumerable.Range(0, h.Length / 2).Select(i => Convert.ToByte(h.Substring(2 * i, 2), 16)).ToArray(); }
    static void Par(MemoryStream m, string name, string slot, string guid, byte type, byte[] val) {
        var h = new List<byte> { 3, 4 }; h.AddRange(BitConverter.GetBytes(Crc(name))); h.Add((byte)(slot == "" ? 0 : 1)); h.AddRange(Hex(slot)); h.Add(type); h.AddRange(Hex(guid)); h.AddRange(val); m.Write(h.ToArray(), 0, h.Count);
    }
    static byte[] F(params float[] v) { return v.SelectMany(BitConverter.GetBytes).ToArray(); }
    static Dictionary<uint, byte[]> Textures(byte[] mat) {
        var p = Bundle.Read(mat).Single(x => x.Tag == "MTPR"); var s = new byte[p.Size]; Array.Copy(mat, p.Off, s, 0, p.Size); var r = new Dictionary<uint, byte[]>(); int o = 1;
        for (int i = 0; i < s[0]; i++) {
            int a = o; uint h = BitConverter.ToUInt32(s, o + 2); o += 6; o += 1 + 4 * s[o]; int ty = s[o]; o += 17;
            if (ty == 6) { int l = s[o++]; if ((l & 0x80) != 0) l = (l & 0x7f) | (s[o++] << 7); o += l + 4; r[h] = s.Skip(a).Take(o - a).ToArray(); }
            else if (ty == 0 || ty == 1) o += 16; else if (ty == 2 || ty == 3) o += 4; else throw new InvalidDataException("unexpected material setting type " + ty);
        }
        return r;
    }
    // Base colour an instance sets for itself, or null.
    public static float[] Colour(byte[] mat) {
        var p = Bundle.Read(mat).Single(x => x.Tag == "MTPR"); int o = p.Off + 1; for (int i = 0; i < mat[p.Off]; i++) { uint h = BitConverter.ToUInt32(mat, o + 2); o += 6; o += 1 + 4 * mat[o]; int ty = mat[o]; o += 17;
            if ((ty == 0 || ty == 1) && (h == 0x53a946b6 || h == 0x44b87fb1 || h == 0x1f0bba20)) return new[] { BitConverter.ToSingle(mat, o), BitConverter.ToSingle(mat, o + 4), BitConverter.ToSingle(mat, o + 8) };
            if (ty == 6) { int l = mat[o++]; if ((l & 0x80) != 0) l = (l & 0x7f) | (mat[o++] << 7); o += l + 4; } else if (ty == 0 || ty == 1) o += 16; else if (ty == 2 || ty == 3) o += 4; else throw new InvalidDataException("unexpected material setting type " + ty); } return null;
    }
    // Side windows: the game's shared glass lets 38-49 % of the light through, with a strong teal cast. Clear car side glass lets about 70 % or more through and is
    // only faintly green. The centre mirror: the game multiplies its live picture by 0.156 (TintColorParam), so it shows about a sixth of the light.
    // Changes one colour in a shared material; cars that set their own keep it. The game checks a CRC over the settings.
    public static byte[] Shade(byte[] mat, string setting, float[] rgb) {
        var b = (byte[])mat.Clone(); var p = Bundle.Read(b).Single(x => x.Tag == "MTPR"); int o = p.Off + 1, hits = 0, end = 0; for (int i = 0; i < b[p.Off]; i++) { uint h = BitConverter.ToUInt32(b, o + 2); o += 6; o += 1 + 4 * b[o]; int ty = b[o]; o += 17; if (h == Crc(setting) && ty == 1) { for (int k = 0; k < 3; k++) Array.Copy(BitConverter.GetBytes(rgb[k]), 0, b, o + 4 * k, 4); hits++; } if (ty == 0 || ty == 1) o += 16; else if (ty == 2 || ty == 3) o += 4; else throw new InvalidDataException("unexpected shared material"); end = o; }
        Func<byte[], uint> sum = d => Crc(d.Skip(p.Off + 1).Take(end - p.Off - 1)); if (hits != 1 || BitConverter.ToUInt32(mat, end) != sum(mat)) throw new InvalidDataException("unexpected shared material"); Array.Copy(BitConverter.GetBytes(sum(b)), 0, b, end, 4); return b;
    }
    // The game's own mirror material shows a slice of the live rear picture: two numbers say where the slice starts and ends, one colour how bright it is.
    // This keeps that material, opens the slice to the whole picture (the layer's own coordinates pick the right piece) and sets the brightness.
    public static byte[] Live(byte[] stock, float bright) {
        var m = new MemoryStream(); m.WriteByte(3); Action<string, float[]> par = (h, v) => { var x = Hex(h); m.Write(x, 0, x.Length); x = F(v); m.Write(x, 0, x.Length); };
        par("0304dfee008f01fa65c0be02a6b99d2aa9cd48499aad98e1aac2d70d", new[] { 0f }); par("030435fe731f01a35acd820247378a0983012c4582916ad32211001a", new[] { 1f }); par("0304e400fc00000162a3f9a396be2a4ca224a7b7957f9045", new[] { bright, bright, bright, 1f });
        m.Write(BitConverter.GetBytes(Crc(m.ToArray().Skip(1))), 0, 4); m.Write(new byte[8], 0, 8); return Bundle.Replace(stock, x => x.Tag == "MTPR", m.ToArray());
    }
    // A camera display lights itself: the same live picture, brighter and a little cooler than glass. Only the colour changes; which slice of the picture it shows stays.
    public static byte[] Display(byte[] stock, float[] rgb) {
        var p = Bundle.Read(stock).Single(x => x.Tag == "MTPR"); int o = p.Off + 1, n = 0; var keep = new MemoryStream();
        for (int i = 0; i < stock[p.Off]; i++) { int a = o; o += 6; o += 1 + 4 * stock[o]; int ty = stock[o]; o += 17; if (ty == 0 || ty == 1) o += 16; else if (ty == 2 || ty == 3) o += 4; else throw new InvalidDataException("unexpected mirror material"); if (BitConverter.ToString(stock, a, 5) == "03-04-E4-00-FC") continue; keep.Write(stock, a, o - a); n++; }
        var m = new MemoryStream(); m.WriteByte((byte)(n + 1)); keep.WriteTo(m); var x1 = Hex("0304e400fc00000162a3f9a396be2a4ca224a7b7957f9045"); m.Write(x1, 0, x1.Length); x1 = F(rgb[0], rgb[1], rgb[2], 1f); m.Write(x1, 0, x1.Length);
        m.Write(BitConverter.GetBytes(Crc(m.ToArray().Skip(1))), 0, 4); m.Write(new byte[8], 0, 8); return Bundle.Replace(stock, x => x.Tag == "MTPR", m.ToArray());
    }
    public const string Parent = @"Game:\Media\cars\_library\materials\_fmnext\label\label_metallic_ch1.materialbin";
    // The game's own solid metal "label" material, tuned the way the game tunes it on badges, but with zero roughness: a perfect mirror.
    // It is used instead of chrome because chrome needs a fifth texture coordinate that mirror glass does not carry.
    public static byte[] Glass(byte[] instance, byte[] label, float tint) {
        var tex = Textures(label); var m = new MemoryStream(); m.WriteByte(8);
        Par(m, "BaseColorOverrideSwitchBool", "bb0b69d5", "faa033a02fe50c43bc4f98b7f0f83d32", 3, new byte[] { 1, 0, 0, 0 });
        Par(m, "BaseColor_OverrideColorParam", "8e4a3910", "edeef3ea31af1e4da6eac86f2a4250b7", 1, F(tint, tint, tint, 1));
        Par(m, "UseMapColorSwichBool", "8c57737f", "99d35787824ab243acda8a723ea6f976", 3, new byte[4]);
        Par(m, "EmissiveSwitchBool", "ac25cd08", "3274cb559bac4f4591d362879cf9f867", 3, new byte[4]);
        Par(m, "Roughness_floatVal", "e3b07ee9", "ddc54b2c30a5f041ab205a6f233a6981", 2, F(0));
        Par(m, "AlphaTransparencyBool", "fbcfd373", "1b967c942a7314488b3880c5993fe6e6", 3, new byte[4]);
        var plain = Crc(m.ToArray().Skip(1)); var pics = new[] { "BaseColorAlpha_Texture", "Normal_Texture" }.SelectMany(n => tex[Crc(n)]).ToArray(); m.Write(pics, 0, pics.Length);
        // the game ends the block with a CRC-32 of the plain settings, one of the textures, and one of the samplers (none here)
        m.Write(BitConverter.GetBytes(plain), 0, 4); m.Write(BitConverter.GetBytes(Crc(pics)), 0, 4); m.Write(new byte[4], 0, 4);
        var path = new[] { (byte)Parent.Length }.Concat(Encoding.ASCII.GetBytes(Parent)).ToArray();
        return Bundle.Replace(Bundle.Replace(instance, x => x.Tag == "MATI", path), x => x.Tag == "MTPR", m.ToArray());
    }
}
// The game's centre mirror shows a live rear camera that never sees the own car. This adds what the driver would see around the rear window: pillars, roof
// edge, seats. It is a thin dark layer 1.2 mm in front of the glass, open where the windows are. rear-view.bin holds the outline per car (worked out by
// tracing the driver's view through the mirror); no game geometry is in it. The layer is added to a dark part of the mirror's own housing.
public class Rear {
    public int Ny; public V3 C, X, Y, G; public double A0, A1, B0, B1; public bool[] S; public short[] H; public sbyte[] N; public byte[] T; public int Nx = 128; public double Lift = 0.0012;
    public static Dictionary<string, Rear> Load(string file) {
        var r = new Dictionary<string, Rear>(); using (var f = new BinaryReader(new GZipStream(File.OpenRead(file), CompressionMode.Decompress), Encoding.UTF8)) {
            if (f.ReadInt32() != 0x31565252) throw new InvalidDataException("rear-view.bin is damaged"); int n = f.ReadInt32();
            for (int i = 0; i < n; i++) { string key = Encoding.UTF8.GetString(f.ReadBytes(f.ReadUInt16())); var q = new Rear { Ny = f.ReadByte() }; Func<V3> v = () => new V3(f.ReadSingle(), f.ReadSingle(), f.ReadSingle()); q.C = v(); q.X = v(); q.Y = v(); q.G = v(); q.A0 = f.ReadSingle(); q.A1 = f.ReadSingle(); q.B0 = f.ReadSingle(); q.B1 = f.ReadSingle();
                int c = (q.Nx + 1) * (q.Ny + 1); q.S = f.ReadBytes(c).Select(x => x != 0).ToArray(); q.H = Enumerable.Range(0, c).Select(k => f.ReadInt16()).ToArray(); q.N = f.ReadBytes(3 * c).Select(x => (sbyte)x).ToArray(); q.T = f.ReadBytes(f.ReadInt32()); r[key] = q; }
        } return r;
    }
    // Points, surface directions and triangles (counter-clockwise seen from the driver) of the layer: marching squares over the outline grid.
    public virtual void Mesh(List<V3> P, List<V3> D, List<int> I, List<double[]> AB = null) {
        int w = Nx + 1, h = Ny + 1; var at = new int[w * h]; var ex = new int[w * h]; var ey = new int[w * h]; int t = 0;
        Func<int, int, V3> pos = (i, j) => C + X * (A0 + (A1 - A0) * j / Nx) + Y * (B0 + (B1 - B0) * i / Ny) + G * (H[i * w + j] * 2e-5 + Lift); Func<int, V3> dir = k => N == null ? G : new V3(N[3 * k], N[3 * k + 1], N[3 * k + 2]).Unit;
        Action<double, double> ab = (i, j) => { if (AB != null) AB.Add(new[] { A0 + (A1 - A0) * j / Nx, B0 + (B1 - B0) * i / Ny }); };
        for (int k = 0; k < w * h; k++) if (S[k]) { at[k] = P.Count; P.Add(pos(k / w, k % w)); ab(k / w, k % w); D.Add(dir(k)); }
        for (int i = 0; i < h; i++) for (int j = 0; j < Nx; j++) { int k = i * w + j; if (S[k] == S[k + 1]) continue; double f = T[t++] / 255.0; ex[k] = P.Count; P.Add(pos(i, j) * (1 - f) + pos(i, j + 1) * f); ab(i, j + f); D.Add(dir(S[k] ? k : k + 1)); }
        for (int i = 0; i < Ny; i++) for (int j = 0; j < w; j++) { int k = i * w + j; if (S[k] == S[k + w]) continue; double f = T[t++] / 255.0; ey[k] = P.Count; P.Add(pos(i, j) * (1 - f) + pos(i + 1, j) * f); ab(i + f, j); D.Add(dir(S[k] ? k : k + w)); }
        if (t != T.Length) throw new InvalidDataException("rear-view.bin does not fit");
        for (int i = 0; i < Ny; i++) for (int j = 0; j < Nx; j++) { int k = i * w + j; var c = new[] { k, k + 1, k + w + 1, k + w }; var e = new[] { ex[k], ey[k + 1], ex[k + w], ey[k] }; var poly = new List<int>(); for (int q = 0; q < 4; q++) { if (S[c[q]]) poly.Add(at[c[q]]); if (S[c[q]] != S[c[(q + 1) % 4]]) poly.Add(e[q]); } for (int q = 2; q < poly.Count; q++) { I.Add(poly[0]); I.Add(poly[q - 1]); I.Add(poly[q]); } }
    }
}
// Side mirrors. The reflecting glass shows the own car well, but the game reflects scenery only up to 100 m away, without most trees, and smears it. Its live rear
// picture has the real scenery, sharp. So a thin layer 0.5 mm in front of the glass shows the piece of that picture this mirror would see.
// side-view.bin holds, per mirror, the outline and where to look in the picture (two smooth formulas).
public class View : Rear {
    public double Size; public double[] Cu, Cv;
    public static Dictionary<string, View> LoadViews(string file) {
        var r = new Dictionary<string, View>(); using (var f = new BinaryReader(new GZipStream(File.OpenRead(file), CompressionMode.Decompress), Encoding.UTF8)) {
            if (f.ReadInt32() != 0x31565352) throw new InvalidDataException("side-view.bin is damaged"); int n = f.ReadInt32();
            for (int i = 0; i < n; i++) { string key = Encoding.UTF8.GetString(f.ReadBytes(f.ReadUInt16())); var q = new View { Nx = f.ReadByte(), Ny = f.ReadByte(), Lift = 0.0005 }; Func<V3> v = () => new V3(f.ReadSingle(), f.ReadSingle(), f.ReadSingle()); q.C = v(); q.X = v(); q.Y = v(); q.G = v(); q.A0 = f.ReadSingle(); q.A1 = f.ReadSingle(); q.B0 = f.ReadSingle(); q.B1 = f.ReadSingle(); q.Size = f.ReadSingle();
                q.Cu = Enumerable.Range(0, 10).Select(k => (double)f.ReadSingle()).ToArray(); q.Cv = Enumerable.Range(0, 10).Select(k => (double)f.ReadSingle()).ToArray(); int c = (q.Nx + 1) * (q.Ny + 1); q.S = f.ReadBytes(c).Select(x => x != 0).ToArray(); q.H = Enumerable.Range(0, c).Select(k => f.ReadInt16()).ToArray(); q.T = f.ReadBytes(f.ReadInt32()); r[key] = q; }
        } return r;
    }
    public virtual double[] At(double[] ab) { double a = ab[0] / Size, b = ab[1] / Size; var t = new[] { 1, a, b, a * a, a * b, b * b, a * a * a, a * a * b, a * b * b, b * b * b }; double u = 0, v = 0; for (int i = 0; i < 10; i++) { u += Cu[i] * t[i]; v += Cv[i] * t[i]; } return new[] { Math.Max(0.002, Math.Min(0.998, u)), Math.Max(0.004, Math.Min(0.996, v)) }; }
}
// The own car's side in a side mirror. That live picture leaves the own car out, and the game reflects its doors and body only now and then: parts vanish from the
// reflection while the driver looks ahead. Up to 0.9.1 the live picture had a hole there, and the hole often showed blurred road instead of the car. Now the car's side
// is a second thin layer, in the car's own paint: its outline and the direction every spot of the body faces, as the mirror shows them, worked out by ray tracing
// (flank-view.bin). The paint itself is copied from the car's own file while installing.
public class Flank : Rear {
    public string Part; public int Paint;
    public static Dictionary<string, Flank> LoadFlanks(string file) {
        var r = new Dictionary<string, Flank>(); using (var f = new BinaryReader(new GZipStream(File.OpenRead(file), CompressionMode.Decompress), Encoding.UTF8)) {
            if (f.ReadInt32() != 0x31564652) throw new InvalidDataException("flank-view.bin is damaged"); int n = f.ReadInt32();
            for (int i = 0; i < n; i++) {
                string key = Encoding.UTF8.GetString(f.ReadBytes(f.ReadUInt16())), part = Encoding.UTF8.GetString(f.ReadBytes(f.ReadUInt16()));
                var q = new Flank { Part = part, Paint = f.ReadInt32(), Nx = f.ReadByte(), Ny = f.ReadByte(), Lift = 0.0010 }; Func<V3> v = () => new V3(f.ReadSingle(), f.ReadSingle(), f.ReadSingle());
                q.C = v(); q.X = v(); q.Y = v(); q.G = v(); q.A0 = f.ReadSingle(); q.A1 = f.ReadSingle(); q.B0 = f.ReadSingle(); q.B1 = f.ReadSingle(); int c = (q.Nx + 1) * (q.Ny + 1);
                q.S = f.ReadBytes(c).Select(x => x != 0).ToArray(); q.H = Enumerable.Range(0, c).Select(k => f.ReadInt16()).ToArray(); q.N = f.ReadBytes(3 * c).Select(x => (sbyte)x).ToArray(); q.T = f.ReadBytes(f.ReadInt32()); r[key] = q;
            }
        } return r;
    }
    public bool Covers(double a, double b) { int j = (int)Math.Round((a - A0) / (A1 - A0) * Nx), i = (int)Math.Round((b - B0) / (B1 - B0) * Ny); return i >= 0 && j >= 0 && i <= Ny && j <= Nx && S[i * (Nx + 1) + j]; }
}
// The warning that US law asks for on a curved passenger mirror: at the lower edge of the glass, letters 4.8 to 6.4 mm high (49 CFR 571.111, S5.4.2). It is etched, so
// here it is the same picture made lighter, never a lamp: it goes dark at night like the real one. Plain strokes, no font file.
public class Etching : View {
    const double High = 0.0050, Pen = 0.00075, Step = 0.0041, Gap = 0.0078; static readonly string[] Lines = { "OBJECTS IN MIRROR ARE", "CLOSER THAN THEY APPEAR" };
    static readonly Dictionary<char, string> Font = new Dictionary<char, string> { { 'A', "00 26 40,1232" }, { 'B', "00 06 36 45 44 33 03,33 42 41 30 00" }, { 'C', "45 36 16 05 01 10 30 41" }, { 'E', "46 06 00 40,0333" }, { 'H', "0006,4046,0343" }, { 'I', "2026" }, { 'J', "46 41 30 10 01" }, { 'L', "06 00 40" }, { 'M', "00 06 23 46 40" }, { 'N', "00 06 40 46" }, { 'O', "10 01 05 16 36 45 41 30 10" }, { 'P', "00 06 36 45 44 33 03" }, { 'R', "00 06 36 45 44 33 03,2340" }, { 'S', "45 36 16 05 04 13 33 42 41 30 10 01" }, { 'T', "0646,2026" }, { 'Y', "06 23 46,2320" } };
    readonly View on; readonly double right, a0, b0; Flank car;
    double Height(double a, double b) { double x = Math.Max(0, Math.Min(on.Nx - 1e-6, (a - on.A0) / (on.A1 - on.A0) * on.Nx)), y = Math.Max(0, Math.Min(on.Ny - 1e-6, (b - on.B0) / (on.B1 - on.B0) * on.Ny)); int j = (int)x, i = (int)y, w = on.Nx + 1; x -= j; y -= i; return ((on.H[i * w + j] * (1 - x) + on.H[i * w + j + 1] * x) * (1 - y) + (on.H[(i + 1) * w + j] * (1 - x) + on.H[(i + 1) * w + j + 1] * x) * y) * 2e-5; }
    bool Clear(double a, double b) { int j = (int)Math.Round((a - on.A0) / (on.A1 - on.A0) * on.Nx), i = (int)Math.Round((b - on.B0) / (on.B1 - on.B0) * on.Ny); return i >= 0 && j >= 0 && i <= on.Ny && j <= on.Nx && on.S[i * (on.Nx + 1) + j] && (car == null || !car.Covers(a, b)); }
    // Null when the two lines do not fit on the glass.
    public static Etching On(View v, Flank car) {
        double half = Lines.Max(l => l.Length) * Step / 2, tall = Gap + High, best = 1e9, at = 0, low = 0; const double edge = 0.003; double mid = 0; int all = 0; for (int i = 0; i <= v.Ny; i++) for (int j = 0; j <= v.Nx; j++) if (v.S[i * (v.Nx + 1) + j]) { mid += v.A0 + (v.A1 - v.A0) * j / v.Nx; all++; } if (all == 0) return null; mid /= all; var probe = new Etching(v, 0, 0) { car = car };
        for (double b = v.B0; b + tall + edge < v.B1; b += 0.001) for (double a = v.A0 + half; a <= v.A1 - half; a += 0.001) { double cost = b - v.B0 + 0.12 * Math.Abs(a - mid); if (cost >= best) continue; bool ok = true; for (int k = 0; k <= 12 && ok; k++) { double q = a - half - edge + (2 * half + 2 * edge) * k / 12; for (int r = 0; r <= 3 && ok; r++) ok = probe.Clear(q, b - edge + (tall + 2 * edge) * r / 3); } if (ok) { best = cost; at = a; low = b; } }
        return best > 1e8 ? null : new Etching(v, at, low);
    }
    Etching(View v, double a, double b) { on = v; C = v.C; X = v.X; Y = v.Y; G = v.G; Size = v.Size; right = v.Y.Cross(v.G * -1).Dot(v.X) < 0 ? -1 : 1; a0 = a; b0 = b; }
    public override double[] At(double[] ab) { return on.At(ab); }
    public override void Mesh(List<V3> P, List<V3> D, List<int> I, List<double[]> AB = null) {
        for (int line = 0; line < 2; line++) for (int n = 0; n < Lines[line].Length; n++) { char ch = Lines[line][n]; if (ch == ' ') continue; double x0 = (n - (Lines[line].Length - 1) / 2.0) * Step - 0.0015, y0 = b0 + (line == 0 ? Gap : 0);
            foreach (var stroke in Font[ch].Split(',')) { var d = stroke.Replace(" ", ""); for (int k = 0; k + 3 < d.Length; k += 2) { double ax = x0 + (d[k] - '0') * 0.00075, ay = y0 + (d[k + 1] - '0') * High / 6, bx = x0 + (d[k + 2] - '0') * 0.00075, by = y0 + (d[k + 3] - '0') * High / 6, l = Math.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay)), ux = (bx - ax) / l * Pen / 2, uy = (by - ay) / l * Pen / 2;
                int f = P.Count; foreach (var c in new[] { new[] { ax - ux + uy, ay - uy - ux }, new[] { bx + ux + uy, by + uy - ux }, new[] { bx + ux - uy, by + uy + ux }, new[] { ax - ux - uy, ay - uy + ux } }) { double a = a0 + right * c[0], b = c[1]; P.Add(C + X * a + Y * b + G * (Height(a, b) + on.Lift + 0.0005)); D.Add(G); if (AB != null) AB.Add(new[] { a, b }); } I.AddRange(new[] { f, f + 1, f + 2, f, f + 2, f + 3 }); } } }
    }
}
// The black rim of a camera display: the picture of the real thing stops a few millimetres before the edge of the glass.
public class Rim : View {
    readonly List<V3[]> loop; readonly double wide; public Rim(List<V3[]> outline, V3 g, double w) { loop = outline; G = g; wide = w; }
    public override double[] At(double[] ab) { return new[] { 0.25 + 0.5 * ab[0], 0.25 + 0.5 * ab[1] }; }
    public override void Mesh(List<V3> P, List<V3> D, List<int> I, List<double[]> AB = null) {
        foreach (var L in loop) { int n = L.Length, f = P.Count; V3 mid = new V3(); foreach (var p in L) mid = mid + p * (1.0 / n); double turn = 0; for (int i = 0; i < n; i++) turn += (L[i] - mid).Cross(L[(i + 1) % n] - mid).Dot(G);
            for (int i = 0; i < n; i++) { V3 e0 = (L[i] - L[(i + n - 1) % n]).Unit, e1 = (L[(i + 1) % n] - L[i]).Unit, m0 = G.Cross(e0).Unit * Math.Sign(turn), m1 = G.Cross(e1).Unit * Math.Sign(turn), m = (m0 + m1).Unit; double k = wide / Math.Max(0.5, m.Dot(m1)); P.Add(L[i] + G * 0.0004); P.Add(L[i] + m * k + G * 0.0004); D.Add(G); D.Add(G); if (AB != null) { AB.Add(new[] { 0.0, i % 2 }); AB.Add(new[] { 1.0, i % 2 }); } }
            for (int i = 0; i < n; i++) { int a = f + 2 * i, b = f + 2 * ((i + 1) % n); I.AddRange(new[] { a, b, b + 1, a, b + 1, a + 1 }); } }
    }
}
public class Result { public string Car, Entry, Mirror, Note; public double Turn, Fov; public byte[] Data; public uint Crc; }
public class Options { public bool Cabin = true, Glass = true; public HashSet<string> Parts = new HashSet<string>(); public Dictionary<string, Flank> Flanks; public int FlankCount; public void Side() { Interlocked.Increment(ref FlankCount); } public int ViewCount; public void Seen(int n) { Interlocked.Add(ref ViewCount, n); } public void LoadParts(string f, string[] cars) { foreach (var l in File.ReadAllLines(f).Skip(1)) if (l.Length > 0 && (cars == null || cars.Length == 0 || cars.Contains(l.Split(',')[0], StringComparer.OrdinalIgnoreCase))) Parts.Add(l.Trim()); }
    public double OuterRadius = 1.4, OuterCarShare = 0.12, OuterPitch = 0, CentreMargin = 4, CentreMaxFov = 40, EyeUp = 0, EyeForward = 0; public float Tint = 1f; public string Seat = "auto"; public HashSet<string> TrueCentre = new HashSet<string>(StringComparer.OrdinalIgnoreCase); public HashSet<string> Digital = new HashSet<string>(StringComparer.OrdinalIgnoreCase); /* cars whose real mirrors in the cabin are camera displays: no pillars or seats in the picture, a brighter and cooler picture, a black rim around the centre one */ public float[] Screen = { 0.86f, 0.92f, 1.0f }; public HashSet<string> Etched = new HashSet<string>(StringComparer.OrdinalIgnoreCase); public float EtchGain = 2.4f; public int EtchCount; public void Etch() { Interlocked.Increment(ref EtchCount); } /* cars whose passenger mirror carries the US warning */ /* trial: real reflecting glass in the centre mirror of these cars */ public Dictionary<string, Rear> Rear; public Dictionary<string, View> Views; public float ViewBright = 0.6f; public float[] Window, Centre; /* side window colour, brightness of the centre mirror's live picture; null = leave alone */ public Dictionary<string, float[]> Light = new Dictionary<string, float[]>();
    // Where the driver's eye is. Not at the seat point: recordings of six cars show it straight behind the hub of the steering wheel, 26 cm above and 56 cm behind it.
    public double EyeAboveHub = 0.262, EyeBehindHub = 0.56;
    // Per mirror: small corrections in degrees (sideways, up), worked out by tracing the view in every car's own shape.
    public Dictionary<string, double[]> Aim = new Dictionary<string, double[]>(); public void LoadAim(string file) { foreach (var l in File.ReadLines(file).Skip(1)) { var c = l.Split(','); if (c.Length >= 3) Aim[c[0]] = new[] { double.Parse(c[1], CultureInfo.InvariantCulture), double.Parse(c[2], CultureInfo.InvariantCulture) }; } }
    public void LoadLight(string file) { foreach (var l in File.ReadLines(file)) { var c = l.Split(','); if (l.StartsWith("#") || c.Length < 3) continue; Light[c[0]] = new[] { float.Parse(c[1], CultureInfo.InvariantCulture), float.Parse(c[2], CultureInfo.InvariantCulture) }; } } }
public static class Car {
    static readonly Regex Glass = new Regex(@"_fmnext\\specialcase\\mirror_(left|right|center)\.materialbin", RegexOptions.IgnoreCase);
    class Skel { public string Name; public int Parent; public double[] M; }
    static List<Skel> Bones(byte[] b, Blob s) { int o = s.Off, n = BitConverter.ToUInt16(b, o); o += 2; var r = new List<Skel>(); for (int i = 0; i < n; i++) { int len = BitConverter.ToInt32(b, o); string name = Encoding.ASCII.GetString(b, o + 4, len); o += 4 + len; var k = new Skel { Name = name, Parent = BitConverter.ToInt16(b, o), M = new double[16] }; o += 6; for (int j = 0; j < 16; j++, o += 4) k.M[j] = BitConverter.ToSingle(b, o); r.Add(k); } return r; }
    static double[] World(List<Skel> S, int i) { var m = S[i].M; for (int p = S[i].Parent; p >= 0; p = S[p].Parent) { var q = S[p].M; var r = new double[16]; for (int a = 0; a < 4; a++) for (int c = 0; c < 4; c++) for (int k = 0; k < 4; k++) r[a * 4 + c] += m[a * 4 + k] * q[k * 4 + c]; m = r; } return m; }
    static V3 Fwd(V3 v, double[] m, double w) { return new V3(v.X * m[0] + v.Y * m[4] + v.Z * m[8] + w * m[12], v.X * m[1] + v.Y * m[5] + v.Z * m[9] + w * m[13], v.X * m[2] + v.Y * m[6] + v.Z * m[10] + w * m[14]); }
    static V3 Back(V3 v, double[] m) { return new V3(v.X * m[0] + v.Y * m[1] + v.Z * m[2], v.X * m[4] + v.Y * m[5] + v.Z * m[6], v.X * m[8] + v.Y * m[9] + v.Z * m[10]); }
    static double S16(byte[] b, int o) { return Math.Max(-1, BitConverter.ToInt16(b, o) / 32767.0); }
    static void W16(byte[] b, int o, double v) { Array.Copy(BitConverter.GetBytes((short)Math.Round(Math.Max(-1, Math.Min(1, v)) * 32767)), 0, b, o, 2); }
    class Mesh { public string Name; public int Mat, Bone, Start, Base, Count, P0, PS, N0, NS; public V3 Sc, Tr; }
    static Mesh ReadMesh(byte[] b, Blob x, Dictionary<int, int> vb) {
        int o = x.Off, e = o + x.Size, h = o + 0x3a; h += 4 + 4 * BitConverter.ToInt32(b, h); int n = BitConverter.ToInt32(b, h + 4); var m = new Mesh { Name = Encoding.ASCII.GetString(x.Meta["Name"]), Mat = BitConverter.ToInt16(b, o + 2), Bone = BitConverter.ToUInt16(b, o + 8), Start = BitConverter.ToInt32(b, o + 0x22), Base = BitConverter.ToInt32(b, o + 0x26), Count = BitConverter.ToInt32(b, o + 0x2a), N0 = -1 };
        for (int k = 0; k < n; k++) { int q = h + 8 + 20 * k, slot = BitConverter.ToInt32(b, q + 4), at; if (!vb.TryGetValue(BitConverter.ToInt32(b, q), out at)) continue; at += 16 + BitConverter.ToInt32(b, q + 12); if (slot == 0) { m.P0 = at; m.PS = BitConverter.ToInt32(b, q + 8); } else if (slot == 1) { m.N0 = at; m.NS = BitConverter.ToInt32(b, q + 8); } }
        m.Sc = new V3(BitConverter.ToSingle(b, e - 32), BitConverter.ToSingle(b, e - 28), BitConverter.ToSingle(b, e - 24)); m.Tr = new V3(BitConverter.ToSingle(b, e - 16), BitConverter.ToSingle(b, e - 12), BitConverter.ToSingle(b, e - 8)); return m;
    }
    internal static byte[] Get(ZipArchiveEntry e) { using (var s = e.Open()) { var m = new MemoryStream((int)e.Length); s.CopyTo(m); return m.ToArray(); } }
    // Car-space box of a part, from every mesh's own box carried through its bone.
    static bool Box(byte[] b, out V3 lo, out V3 hi) {
        var B = Bundle.Read(b); var S = Bones(b, B.First(x => x.Tag == "Skel")); lo = new V3(9e9, 9e9, 9e9); hi = new V3(-9e9, -9e9, -9e9); bool any = false;
        foreach (var x in B.Where(q => q.Tag == "Mesh" && q.Meta.ContainsKey("BBox"))) { var d = x.Meta["BBox"]; if (d.Length < 24) continue; var f = Enumerable.Range(0, 6).Select(i => (double)BitConverter.ToSingle(d, 4 * i)).ToArray(); int bone = BitConverter.ToUInt16(b, x.Off + 8); if (bone >= S.Count) continue; var W = World(S, bone);
            for (int c = 0; c < 8; c++) { var p = Fwd(new V3(f[(c & 1) * 3], f[1 + (c >> 1 & 1) * 3], f[2 + (c >> 2) * 3]), W, 1); lo = new V3(Math.Min(lo.X, p.X), Math.Min(lo.Y, p.Y), Math.Min(lo.Z, p.Z)); hi = new V3(Math.Max(hi.X, p.X), Math.Max(hi.Y, p.Y), Math.Max(hi.Z, p.Z)); any = true; } }
        return any;
    }
    // How well a housing part suits the layer: plain, dark, colourless surfaces first. 99 = unusable (glass, print, bright or shiny).
    static double Suits(byte[] b, Blob mat, bool trim = false) {
        var t = Encoding.GetEncoding(28591).GetString(b, mat.Off, mat.Size).ToLowerInvariant(); var m = Regex.Match(t, @"([a-z0-9_]+)\.materialbin"); if (!m.Success) return 99; string n = m.Groups[1].Value;
        double s = n == "plastic" ? 0 : n == "rubber" ? 0.5 : n.StartsWith("leather") || n == "cloth" ? 1 : n == "paintedmetal" ? 1.5 : n == "blackhole" || n == "blackframe" ? 3 : 99; if (s > 90) return s;
        var inner = new byte[mat.Size]; Array.Copy(b, mat.Off, inner, 0, mat.Size); float[] c; try { c = Material.Colour(inner); } catch (Exception) { return 99; } if (c == null) return s + (s < 3 ? 1.2 : 0);
        double l = (c[0] + c[1] + c[2]) / 3, spread = Math.Max(c[0], Math.Max(c[1], c[2])) - Math.Min(c[0], Math.Min(c[1], c[2])); if (trim && (n.StartsWith("leather") || n == "cloth" || n == "paintedmetal")) return s + l + spread; return l > 0.25 || spread > 0.05 ? 99 : s + (l < 0.008 ? 0.4 : l > 0.1 ? 0.8 : 0);
    }
    static byte[] Tail(byte[] b, Blob x, List<byte[]> add, int stride) { var r = new MemoryStream(); int n = BitConverter.ToInt32(b, x.Off), size = BitConverter.ToInt32(b, x.Off + 4); r.Write(b, x.Off, 16 + size); foreach (var a in add) r.Write(a, 0, a.Length); var d = r.ToArray(); Bundle.Put(d, 4, d.Length - 16); Bundle.Put(d, 0, n + add.Sum(a => a.Length) / stride); return d; }
    static byte[] AddRear(byte[] b, List<Blob> B, HashSet<int> mats, Rear rv, float[] lit, out string why) {
        why = ""; var S = Bones(b, B.First(x => x.Tag == "Skel")); var vb = B.Where(x => x.Tag == "VerB").ToDictionary(x => x.Id, x => x.Off); var ib = B.Single(x => x.Tag == "IndB"); int stride = BitConverter.ToUInt16(b, ib.Off + 8);
        var P = new List<V3>(); var D = new List<V3>(); var I = new List<int>(); rv.Mesh(P, D, I); int glassBone = B.Where(x => x.Tag == "Mesh" && mats.Contains(BitConverter.ToInt16(b, x.Off + 2)) && BitConverter.ToInt32(b, x.Off + 0x2a) > 0).Select(x => (int)BitConverter.ToUInt16(b, x.Off + 8)).First();
        string level = B.Any(x => x.Tag == "Mesh" && Encoding.ASCII.GetString(x.Meta["Name"]).Contains("LODS0")) ? "LODS0" : "LOD0"; var pick = new List<Tuple<double, Blob>>(); foreach (var x in B.Where(q => q.Tag == "Mesh")) {
            string nm = Encoding.ASCII.GetString(x.Meta["Name"]); int id = BitConverter.ToInt16(b, x.Off + 2); if (!nm.Contains(level) || id < 0 || mats.Contains(id) || BitConverter.ToInt32(b, x.Off + 0x2a) < 3) continue; var mt = B.FirstOrDefault(q => q.Tag == "MatI" && q.Id == id); if (mt == null) continue; double s = Suits(b, mt); if (s > 90) { s = 40 + Suits(b, mt, true); if (s > 90) continue; } /* chrome housings: the sun visors, which carry the colour of the car's own trim */
            var m = ReadMesh(b, x, vb); if (m.N0 < 0 || m.PS != 8) continue; if (m.Bone != glassBone) s += 2; if (nm.IndexOf("rearviewMirror_", StringComparison.OrdinalIgnoreCase) < 0) s += 0.3; var W0 = World(S, m.Bone);
            if (P.Any(p => { var l = Back(p - new V3(W0[12], W0[13], W0[14]), W0) - m.Tr; return Math.Abs(l.X) > m.Sc.X * 0.9999 || Math.Abs(l.Y) > m.Sc.Y * 0.9999 || Math.Abs(l.Z) > m.Sc.Z * 0.9999; })) s += 20; /* its box of coordinates must be widened first: last choice */ pick.Add(Tuple.Create(s, x)); }
        if (pick.Count == 0) { why = "no plain dark part of the housing to carry the rear view"; return null; } var best = pick.OrderBy(q => q.Item1).ThenBy(q => q.Item2.Off).First(); var use = best.Item2; bool widen = best.Item1 % 40 >= 20; var M = ReadMesh(b, use, vb); var W = World(S, M.Bone);
        for (int i = 0; i < 3; i++) for (int k = 0; k < 3; k++) { double dot = 0; for (int q = 0; q < 3; q++) dot += W[i * 4 + q] * W[k * 4 + q]; if (Math.Abs(dot - (i == k ? 1 : 0)) > 1e-3) { why = "mirror part is scaled"; return null; } }
        var old = Enumerable.Range(M.Start, M.Count).Select(i => M.Base + (stride == 4 ? BitConverter.ToInt32(b, ib.Off + 16 + 4 * i) : BitConverter.ToUInt16(b, ib.Off + 16 + 2 * i))).ToArray(); var uniq = old.Distinct().OrderBy(i => i).ToArray(); var num = new Dictionary<int, int>(); foreach (int i in uniq) num[i] = num.Count; int nv = uniq.Length + P.Count; if (stride == 2 && nv > 65000) { why = "too many points"; return null; }
        Func<int, V3> pos = i => Fwd(new V3(S16(b, M.P0 + i * 8) * M.Sc.X + M.Tr.X, S16(b, M.P0 + i * 8 + 2) * M.Sc.Y + M.Tr.Y, S16(b, M.P0 + i * 8 + 4) * M.Sc.Z + M.Tr.Z), W, 1), nor = i => Fwd(new V3(S16(b, M.P0 + i * 8 + 6), S16(b, M.N0 + i * M.NS), S16(b, M.N0 + i * M.NS + 2)), W, 0).Unit;
        double turn = 0; for (int t = 0; t + 2 < old.Length; t += 3) turn += (pos(old[t + 1]) - pos(old[t])).Cross(pos(old[t + 2]) - pos(old[t])).Dot(nor(old[t]) + nor(old[t + 1]) + nor(old[t + 2]));
        int like = uniq.OrderByDescending(i => nor(i).Dot(rv.G) - (pos(i) - rv.C).Len).First(); // the frame of the mirror facing the driver: same light, same surface
        var uvNew = new float[4]; bool uvSet = false; var p0 = new List<byte[]>(); var p1 = new List<byte[]>(); foreach (int i in uniq) { var a = new byte[8]; Array.Copy(b, M.P0 + i * 8, a, 0, 8); p0.Add(a); a = new byte[M.NS]; Array.Copy(b, M.N0 + i * M.NS, a, 0, M.NS); p1.Add(a); }
        // Points are stored as a fraction of a box per mesh. Where the layer reaches past that box, widen it and restate the old points (they move less than 0.02 mm).
        V3 boxS = M.Sc, boxT = M.Tr; if (widen) {
            V3 a0 = boxT - boxS, a1 = boxT + boxS; foreach (var p in P) { var l = Back(p - new V3(W[12], W[13], W[14]), W); a0 = new V3(Math.Min(a0.X, l.X - 1e-3), Math.Min(a0.Y, l.Y - 1e-3), Math.Min(a0.Z, l.Z - 1e-3)); a1 = new V3(Math.Max(a1.X, l.X + 1e-3), Math.Max(a1.Y, l.Y + 1e-3), Math.Max(a1.Z, l.Z + 1e-3)); }
            boxS = (a1 - a0) * 0.5; boxT = (a0 + a1) * 0.5; boxS = new V3((float)boxS.X, (float)boxS.Y, (float)boxS.Z); boxT = new V3((float)boxT.X, (float)boxT.Y, (float)boxT.Z);
            foreach (var a in p0) { W16(a, 0, (S16(a, 0) * M.Sc.X + M.Tr.X - boxT.X) / boxS.X); W16(a, 2, (S16(a, 2) * M.Sc.Y + M.Tr.Y - boxT.Y) / boxS.Y); W16(a, 4, (S16(a, 4) * M.Sc.Z + M.Tr.Z - boxT.Z) / boxS.Z); } }
        var lo = new V3(9e9, 9e9, 9e9); var hi = lo * -1; for (int i = 0; i < P.Count; i++) { var l = Back(P[i] - new V3(W[12], W[13], W[14]), W); lo = new V3(Math.Min(lo.X, l.X), Math.Min(lo.Y, l.Y), Math.Min(lo.Z, l.Z)); hi = new V3(Math.Max(hi.X, l.X), Math.Max(hi.Y, l.Y), Math.Max(hi.Z, l.Z)); var n = Back(D[i], W).Unit; var a = new byte[8]; W16(a, 0, (l.X - boxT.X) / boxS.X); W16(a, 2, (l.Y - boxT.Y) / boxS.Y); W16(a, 4, (l.Z - boxT.Z) / boxS.Z); W16(a, 6, n.X); p0.Add(a); a = new byte[M.NS]; Array.Copy(b, M.N0 + like * M.NS, a, 0, M.NS); W16(a, 0, n.Y); W16(a, 2, n.Z); p1.Add(a); }
        // The housing sits deep in its own baked shadow (third texture coordinate, as for the side glass). Give the layer the fully lit point instead, so seats and
        // pillars show their shape. The coordinates are stored as a fraction of a range per mesh: widen the range where the point lies outside, and restate the old ones.
        int uvAt = use.Off + use.Size - 80; if (lit != null && M.NS >= 16) for (int k = 0; k < 2; k++) {
            double off = BitConverter.ToSingle(b, uvAt + 8 * k), sc = BitConverter.ToSingle(b, uvAt + 8 * k + 4), l0 = Math.Min(Math.Min(off, off + sc), lit[k]), l1 = Math.Max(Math.Max(off, off + sc), lit[k]), span = Math.Max(1e-6, l1 - l0);
            for (int i = 0; i < p1.Count; i++) { double u = i < uniq.Length ? off + sc * BitConverter.ToUInt16(p1[i], 12 + 2 * k) / 65535.0 : lit[k]; Array.Copy(BitConverter.GetBytes((ushort)Math.Round(Math.Max(0, Math.Min(1, (u - l0) / span)) * 65535)), 0, p1[i], 12 + 2 * k, 2); }
            uvNew[2 * k] = (float)l0; uvNew[2 * k + 1] = (float)span; uvSet = true; }
        var ix = old.Select(i => num[i]).ToList(); for (int t = 0; t < I.Count; t += 3) { ix.Add(uniq.Length + I[t]); ix.Add(uniq.Length + I[t + (turn < 0 ? 2 : 1)]); ix.Add(uniq.Length + I[t + (turn < 0 ? 1 : 2)]); }
        var add = new List<byte[]> { ix.SelectMany(i => stride == 4 ? BitConverter.GetBytes(i) : BitConverter.GetBytes((ushort)i)).ToArray() }; int start = BitConverter.ToInt32(b, ib.Off); string name = Encoding.ASCII.GetString(use.Meta["Name"]); int o = use.Off, h = o + 0x3a; h += 4 + 4 * BitConverter.ToInt32(b, h); int ns = BitConverter.ToInt32(b, h + 4), v0 = -1, v1 = -1; b = (byte[])b.Clone();
        for (int k = 0; k < ns; k++) { int q = h + 8 + 20 * k, slot = BitConverter.ToInt32(b, q + 4), id = BitConverter.ToInt32(b, q); if (slot > 1) { why = "unexpected extra data on the housing"; return null; } if (slot == 0) v0 = id; else v1 = id; Bundle.Put(b, q + 12, BitConverter.ToInt32(b, vb[id] + 4)); }
        if (widen) { var six = new[] { boxS.X, boxS.Y, boxS.Z, boxT.X, boxT.Y, boxT.Z }; for (int k = 0; k < 6; k++) Array.Copy(BitConverter.GetBytes((float)six[k]), 0, b, use.Off + use.Size - (k < 3 ? 32 : 28) + 4 * k, 4); }
        if (uvSet) for (int k = 0; k < 4; k++) Array.Copy(BitConverter.GetBytes(uvNew[k]), 0, b, uvAt + 4 * k, 4);
        Bundle.Put(b, o + 0x22, start); Bundle.Put(b, o + 0x26, 0); Bundle.Put(b, o + 0x2a, ix.Count); Bundle.Put(b, o + 0x2e, ix.Count / 3); Array.Copy(BitConverter.GetBytes((float)(nv / (ix.Count / 3.0))), 0, b, o + 0x32, 4); Bundle.Put(b, o + 0x36, nv);
        int mc = BitConverter.ToUInt16(b, use.Entry + 6), mo = BitConverter.ToInt32(b, use.Entry + 8); for (int j = 0; j < mc; j++) { int q = mo + 8 * j; if (Encoding.ASCII.GetString(b, q, 4) != "xoBB") continue; int d = q + BitConverter.ToUInt16(b, q + 6); var l = new[] { lo.X, lo.Y, lo.Z, hi.X, hi.Y, hi.Z }; for (int k = 0; k < 6; k++) { float f = BitConverter.ToSingle(b, d + 4 * k); f = k < 3 ? Math.Min(f, (float)l[k]) : Math.Max(f, (float)l[k]); Array.Copy(BitConverter.GetBytes(f), 0, b, d + 4 * k, 4); } }
        var i1 = Tail(b, ib, add, stride); b = Bundle.Replace(b, x => x.Tag == "IndB", i1); var z0 = Bundle.Read(b).Single(x => x.Tag == "VerB" && x.Id == v0); b = Bundle.Replace(b, x => x.Tag == "VerB" && x.Id == v0, Tail(b, z0, p0, 8)); var z1 = Bundle.Read(b).Single(x => x.Tag == "VerB" && x.Id == v1); b = Bundle.Replace(b, x => x.Tag == "VerB" && x.Id == v1, Tail(b, z1, p1, M.NS));
        why = name; return b;
    }
    // Adds the live picture layer in front of glass mesh number k: one new mesh and one new material. Its points follow the nearest glass point when the mirror shakes or is hit.
    static byte[] AddView(byte[] b, int k, View sv, Dictionary<int, byte[]> stock, float bright, out string why) {
        why = ""; var B = Bundle.Read(b); var S = Bones(b, B.First(x => x.Tag == "Skel")); var vb = B.Where(x => x.Tag == "VerB").ToDictionary(x => x.Id, x => x.Off); var ib = B.Single(x => x.Tag == "IndB"); int stride = BitConverter.ToUInt16(b, ib.Off + 8);
        var g = B.Where(x => x.Tag == "Mesh").ElementAt(k); var M = ReadMesh(b, g, vb); byte[] mat; if (!stock.TryGetValue(M.Mat, out mat)) { why = "not a mirror"; return null; } if (M.PS != 8 || M.NS != 36) { why = "unexpected point layout"; return null; }
        var W = World(S, M.Bone); for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) { double dot = 0; for (int q = 0; q < 3; q++) dot += W[i * 4 + q] * W[j * 4 + q]; if (Math.Abs(dot - (i == j ? 1 : 0)) > 1e-3) { why = "mirror part is scaled"; return null; } }
        var P = new List<V3>(); var D = new List<V3>(); var I = new List<int>(); var AB = new List<double[]>(); sv.Mesh(P, D, I, AB); if (I.Count < 30) { why = "no room for the picture"; return null; }
        int o = g.Off, nl = BitConverter.ToInt32(b, o + 0x3a), h = o + 0x3e + 4 * nl, ns = BitConverter.ToInt32(b, h + 4), tail = h + 8 + 20 * ns, morph = BitConverter.ToInt32(b, tail), skin = BitConverter.ToInt32(b, tail + 4), v0 = -1, v1 = -1, s1 = 0;
        for (int q = 0; q < ns; q++) { int slot = BitConverter.ToInt32(b, h + 12 + 20 * q); if (slot == 0) v0 = BitConverter.ToInt32(b, h + 8 + 20 * q); else if (slot == 1) { v1 = BitConverter.ToInt32(b, h + 8 + 20 * q); s1 = BitConverter.ToInt32(b, h + 20 + 20 * q); } else { why = "unexpected extra data on the glass"; return null; } }
        int c0 = BitConverter.ToInt32(b, vb[v0]), c1 = BitConverter.ToInt32(b, vb[v1]); if (c0 < c1 || stride == 2 && c1 + P.Count > 65000) { why = "too many points"; return null; }
        var ids = Enumerable.Range(M.Start, M.Count).Select(i => M.Base + (stride == 4 ? BitConverter.ToInt32(b, ib.Off + 16 + 4 * i) : BitConverter.ToUInt16(b, ib.Off + 16 + 2 * i))).Distinct().ToArray();
        Func<int, V3> pos = i => Fwd(new V3(S16(b, M.P0 + i * 8) * M.Sc.X + M.Tr.X, S16(b, M.P0 + i * 8 + 2) * M.Sc.Y + M.Tr.Y, S16(b, M.P0 + i * 8 + 4) * M.Sc.Z + M.Tr.Z), W, 1), nor = i => Fwd(new V3(S16(b, M.P0 + i * 8 + 6), S16(b, M.N0 + i * 36), S16(b, M.N0 + i * 36 + 2)), W, 0).Unit;
        var front = ids.Where(i => nor(i).Dot(sv.G) > 0.3).Select(i => Tuple.Create(i, pos(i))).ToArray(); if (front.Length < 3) { why = "no even glass"; return null; } var like = P.Select(p => front.OrderBy(q => (q.Item2 - p).Len).First().Item1).ToArray(); if (P.Select((p, i) => (p - pos(like[i])).Len).Max() > 0.2) { why = "the outline does not fit this mirror"; return null; }
        // damage and shake data: the row number is the point number (points at the same place have equal rows in the original files)
        var known = new HashSet<int>(); for (int i = nl / 2; i < nl; i++) known.Add(BitConverter.ToInt32(b, o + 0x3e + 4 * i)); bool moves = morph >= 0 || skin >= 0; if (moves != nl > 0 || nl > 0 && ids.Any(i => !known.Contains(i + s1 / 36))) { why = "unexpected damage data"; return null; }
        var L = P.Select(p => Back(p - new V3(W[12], W[13], W[14]), W)).ToArray(); V3 lo = new V3(L.Min(p => p.X), L.Min(p => p.Y), L.Min(p => p.Z)), hi = new V3(L.Max(p => p.X), L.Max(p => p.Y), L.Max(p => p.Z)), t0 = M.Tr - M.Sc, t1 = M.Tr + M.Sc; V3 sc = M.Sc, tr = M.Tr;
        if (lo.X < t0.X || lo.Y < t0.Y || lo.Z < t0.Z || hi.X > t1.X || hi.Y > t1.Y || hi.Z > t1.Z) { t0 = new V3(Math.Min(t0.X, lo.X - 1e-4), Math.Min(t0.Y, lo.Y - 1e-4), Math.Min(t0.Z, lo.Z - 1e-4)); t1 = new V3(Math.Max(t1.X, hi.X + 1e-4), Math.Max(t1.Y, hi.Y + 1e-4), Math.Max(t1.Z, hi.Z + 1e-4)); sc = (t1 - t0) * 0.5; tr = (t0 + t1) * 0.5; sc = new V3((float)sc.X, (float)sc.Y, (float)sc.Z); tr = new V3((float)tr.X, (float)tr.Y, (float)tr.Z); }
        var uv = AB.Select(sv.At).ToArray(); double u0 = uv.Min(q => q[0]), u1 = uv.Max(q => q[0]) - u0, w0 = uv.Min(q => q[1]), w1 = uv.Max(q => q[1]) - w0; var a0 = new List<byte[]>(); var a1 = new List<byte[]>();
        for (int i = 0; i < P.Count; i++) { var a = new byte[8]; W16(a, 0, (L[i].X - tr.X) / sc.X); W16(a, 2, (L[i].Y - tr.Y) / sc.Y); W16(a, 4, (L[i].Z - tr.Z) / sc.Z); Array.Copy(b, M.P0 + like[i] * 8 + 6, a, 6, 2); a0.Add(a); a = new byte[36]; Array.Copy(b, M.N0 + like[i] * 36, a, 0, 36); Array.Copy(BitConverter.GetBytes((ushort)Math.Round((uv[i][0] - u0) / u1 * 65535)), 0, a, 4, 2); Array.Copy(BitConverter.GetBytes((ushort)Math.Round((uv[i][1] - w0) / w1 * 65535)), 0, a, 6, 2); a1.Add(a); }
        // same winding as the glass
        double turn = 0; Func<int, int> at = i => M.Base + (stride == 4 ? BitConverter.ToInt32(b, ib.Off + 16 + 4 * i) : BitConverter.ToUInt16(b, ib.Off + 16 + 2 * i)); for (int t = M.Start; t + 2 < M.Start + M.Count; t += 3) turn += (pos(at(t + 1)) - pos(at(t))).Cross(pos(at(t + 2)) - pos(at(t))).Dot(nor(at(t)) + nor(at(t + 1)) + nor(at(t + 2)));
        double mine = 0; for (int t = 0; t < I.Count; t += 3) mine += (P[I[t + 1]] - P[I[t]]).Cross(P[I[t + 2]] - P[I[t]]).Dot(sv.G); if (turn * mine < 0) for (int t = 0; t < I.Count; t += 3) { int q = I[t + 1]; I[t + 1] = I[t + 2]; I[t + 2] = q; }
        // the new mesh: a copy of the glass mesh's record with its own ranges
        int first = c1, nv = P.Count; var list = moves ? Enumerable.Range(first, nv).Concat(Enumerable.Range(first, nv)).SelectMany(BitConverter.GetBytes).ToArray() : new byte[0]; var r = new byte[0x3e + list.Length + (o + g.Size - h)]; Array.Copy(b, o, r, 0, 0x3a); Bundle.Put(r, 0x3a, list.Length / 4); list.CopyTo(r, 0x3e); int rh = 0x3e + list.Length; Array.Copy(b, h, r, rh, o + g.Size - h);
        int id = B.Where(x => x.Tag == "MatI").Max(x => x.Id) + 1; r[2] = (byte)id; r[3] = (byte)(id >> 8); Bundle.Put(r, 0x22, BitConverter.ToInt32(b, ib.Off)); Bundle.Put(r, 0x26, 0); Bundle.Put(r, 0x2a, I.Count); Bundle.Put(r, 0x2e, I.Count / 3); Array.Copy(BitConverter.GetBytes((float)(nv / (I.Count / 3.0))), 0, r, 0x32, 4); Bundle.Put(r, 0x36, nv);
        for (int q = 0; q < ns; q++) Bundle.Put(r, rh + 20 + 20 * q, BitConverter.ToInt32(r, rh + 12 + 20 * q) == 0 ? (c0 - c1) * 8 : 0);
        Action<int, double> f = (p, v) => Array.Copy(BitConverter.GetBytes((float)v), 0, r, p, 4); f(r.Length - 112, u0); f(r.Length - 108, u1); f(r.Length - 104, w0); f(r.Length - 100, w1); f(r.Length - 32, sc.X); f(r.Length - 28, sc.Y); f(r.Length - 24, sc.Z); f(r.Length - 16, tr.X); f(r.Length - 12, tr.Y); f(r.Length - 8, tr.Z);
        Func<string, int, List<byte[]>, bool> grow = (tag, bid, add) => { var z = Bundle.Read(b).Single(x => x.Tag == tag && x.Id == bid); b = Bundle.Replace(b, x => x.Tag == tag && x.Id == bid, Tail(b, z, add, BitConverter.ToUInt16(b, z.Off + 8))); return true; };
        foreach (var it in new[] { Tuple.Create("MBuf", morph), Tuple.Create("Skin", skin) }) if (it.Item2 >= 0) { var z = Bundle.Read(b).Single(x => x.Tag == it.Item1 && x.Id == it.Item2); int st = BitConverter.ToUInt16(b, z.Off + 8); if (BitConverter.ToInt32(b, z.Off) != c1) { why = "unexpected damage data"; return null; } var from = b; int z0 = z.Off + 16; grow(it.Item1, it.Item2, like.Select(i => { var a = new byte[st]; Array.Copy(from, z0 + (i + s1 / 36) * st, a, 0, st); return a; }).ToList()); }
        grow("IndB", ib.Id, new List<byte[]>(I.Select(i => stride == 4 ? BitConverter.GetBytes(first + i) : BitConverter.GetBytes((ushort)(first + i))))); grow("VerB", v0, a0); grow("VerB", v1, a1);
        B = Bundle.Read(b); var modl = B.Single(x => x.Tag == "Modl"); foreach (int q in new[] { 0, 6 }) { int n = BitConverter.ToUInt16(b, modl.Off + q) + 1; b[modl.Off + q] = (byte)n; b[modl.Off + q + 1] = (byte)(n >> 8); }
        var box = new[] { lo.X, lo.Y, lo.Z, hi.X, hi.Y, hi.Z }.SelectMany(v => BitConverter.GetBytes((float)v)).ToArray(); int mi = B.FindIndex(x => x.Tag == "Mesh") + k, li = B.FindLastIndex(x => x.Tag == "MatI");
        b = Bundle.Insert(b, new List<Bundle.Extra> { new Bundle.Extra { After = li, Data = Material.Live(mat, bright), Meta = new Dictionary<string, byte[]> { { "Name", Encoding.ASCII.GetBytes("mirrorview" + id) }, { "Id  ", BitConverter.GetBytes(id) } } }, new Bundle.Extra { After = mi, Data = r, Meta = new Dictionary<string, byte[]> { { "BBox", box } } } }); return b;
    }
    static bool Near0(Mesh m) { return m.Name.Contains("LODS0") || m.Name.Contains("LOD0"); }
    // Adds the own car's side in front of the live picture: one new mesh and one new material, the car's own paint. The new mesh takes over the record of a mesh of the same
    // housing with the point layout that paint needs (the housing's own paint where it has some); texture spots, tint and tangents all come from one point of it.
    static byte[] AddFlank(byte[] b, Flank fl, int glassBone, byte[] paint, byte[] paintName, float[] lit, out string why) {
        why = ""; var B = Bundle.Read(b); var S = Bones(b, B.First(x => x.Tag == "Skel")); var vb = B.Where(x => x.Tag == "VerB").ToDictionary(x => x.Id, x => x.Off); var ib = B.Single(x => x.Tag == "IndB"); int stride = BitConverter.ToUInt16(b, ib.Off + 8);
        var P = new List<V3>(); var D = new List<V3>(); var I = new List<int>(); fl.Mesh(P, D, I); if (I.Count < 30) { why = "too small to see"; return null; }
        var painted = new HashSet<int>(B.Where(x => x.Tag == "MatI" && Encoding.GetEncoding(28591).GetString(b, x.Off, x.Size).IndexOf("\\carpaint.materialbin", StringComparison.OrdinalIgnoreCase) >= 0).Select(x => x.Id));
        var parts = B.Where(x => x.Tag == "Mesh").ToList(); why = "no part of the housing can carry the paint";
        foreach (var x in parts.Select(q => new { Blob = q, M = ReadMesh(b, q, vb) }).Where(q => q.M.Mat >= 0 && q.M.Count >= 3 && Near0(q.M) && q.M.N0 >= 0 && q.M.PS == 8 && q.M.NS == 40).OrderBy(q => q.M.Bone == glassBone ? 0 : 1).ThenBy(q => painted.Contains(q.M.Mat) ? 0 : 1).ThenByDescending(q => q.M.Count)) {
            if (x.M.Bone != glassBone) break; string no; var d = AddFlank(b, B, S, vb, ib, stride, x.Blob, x.M, P, D, I, fl, paint, paintName, lit, out no); if (d != null) { why = x.M.Name; return d; } why = no; }
        return null;
    }
    static byte[] AddFlank(byte[] b, List<Blob> B, List<Skel> S, Dictionary<int, int> vb, Blob ib, int stride, Blob g, Mesh M, List<V3> P, List<V3> D, List<int> I0, Flank fl, byte[] paint, byte[] paintName, float[] lit, out string why) {
        why = ""; var I = new List<int>(I0); int NS = M.NS, k = B.Where(x => x.Tag == "Mesh").ToList().IndexOf(g);
        var W = World(S, M.Bone); for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) { double dot = 0; for (int q = 0; q < 3; q++) dot += W[i * 4 + q] * W[j * 4 + q]; if (Math.Abs(dot - (i == j ? 1 : 0)) > 1e-3) { why = "mirror part is scaled"; return null; } }
        int o = g.Off, nl = BitConverter.ToInt32(b, o + 0x3a), h = o + 0x3e + 4 * nl, ns = BitConverter.ToInt32(b, h + 4), tail = h + 8 + 20 * ns, morph = BitConverter.ToInt32(b, tail), skin = BitConverter.ToInt32(b, tail + 4), v0 = -1, v1 = -1, s1 = 0;
        for (int q = 0; q < ns; q++) { int slot = BitConverter.ToInt32(b, h + 12 + 20 * q); if (slot == 0) v0 = BitConverter.ToInt32(b, h + 8 + 20 * q); else if (slot == 1) { v1 = BitConverter.ToInt32(b, h + 8 + 20 * q); s1 = BitConverter.ToInt32(b, h + 20 + 20 * q); } else { why = "unexpected extra data on the housing"; return null; } }
        int c0 = BitConverter.ToInt32(b, vb[v0]), c1 = BitConverter.ToInt32(b, vb[v1]); if (c0 < c1 || stride == 2 && c1 + P.Count > 65000) { why = "too many points"; return null; }
        Func<int, int> at = i => M.Base + (stride == 4 ? BitConverter.ToInt32(b, ib.Off + 16 + 4 * i) : BitConverter.ToUInt16(b, ib.Off + 16 + 2 * i)); var ids = Enumerable.Range(M.Start, M.Count).Select(at).Distinct().ToArray();
        Func<int, V3> pos = i => Fwd(new V3(S16(b, M.P0 + i * 8) * M.Sc.X + M.Tr.X, S16(b, M.P0 + i * 8 + 2) * M.Sc.Y + M.Tr.Y, S16(b, M.P0 + i * 8 + 4) * M.Sc.Z + M.Tr.Z), W, 1), nor = i => Fwd(new V3(S16(b, M.P0 + i * 8 + 6), S16(b, M.N0 + i * NS), S16(b, M.N0 + i * NS + 2)), W, 0).Unit;
        var there = ids.Select(i => Tuple.Create(i, pos(i))).ToArray(); var like = P.Select(p => there.OrderBy(q => (q.Item2 - p).Len).First().Item1).ToArray(); if (P.Select((p, i) => (p - pos(like[i])).Len).Max() > 0.35) { why = "the outline does not fit this mirror"; return null; } int one = like[P.Count / 2];
        // damage and shake data: the row number is the point number
        var known = new HashSet<int>(); for (int i = nl / 2; i < nl; i++) known.Add(BitConverter.ToInt32(b, o + 0x3e + 4 * i)); bool moves = morph >= 0 || skin >= 0; if (moves != nl > 0 || nl > 0 && ids.Any(i => !known.Contains(i + s1 / NS))) { why = "unexpected damage data"; return null; }
        var L = P.Select(p => Back(p - new V3(W[12], W[13], W[14]), W)).ToArray(); V3 lo = new V3(L.Min(p => p.X), L.Min(p => p.Y), L.Min(p => p.Z)), hi = new V3(L.Max(p => p.X), L.Max(p => p.Y), L.Max(p => p.Z)), sc = (hi - lo) * 0.5 + new V3(1e-4, 1e-4, 1e-4), tr = (hi + lo) * 0.5; sc = new V3((float)sc.X, (float)sc.Y, (float)sc.Z); tr = new V3((float)tr.X, (float)tr.Y, (float)tr.Z);
        var a0 = new List<byte[]>(); var a1 = new List<byte[]>(); for (int i = 0; i < P.Count; i++) { var n = Back(D[i], W).Unit; var a = new byte[8]; W16(a, 0, (L[i].X - tr.X) / sc.X); W16(a, 2, (L[i].Y - tr.Y) / sc.Y); W16(a, 4, (L[i].Z - tr.Z) / sc.Z); W16(a, 6, n.X); a0.Add(a); a = new byte[NS]; Array.Copy(b, M.N0 + one * NS, a, 0, NS); W16(a, 0, n.Y); W16(a, 2, n.Z); a1.Add(a); }
        double turn = 0; for (int t = M.Start; t + 2 < M.Start + M.Count; t += 3) turn += (pos(at(t + 1)) - pos(at(t))).Cross(pos(at(t + 2)) - pos(at(t))).Dot(nor(at(t)) + nor(at(t + 1)) + nor(at(t + 2)));
        double mine = 0; for (int t = 0; t < I.Count; t += 3) mine += (P[I[t + 1]] - P[I[t]]).Cross(P[I[t + 2]] - P[I[t]]).Dot(fl.G); if (turn * mine < 0) for (int t = 0; t < I.Count; t += 3) { int q = I[t + 1]; I[t + 1] = I[t + 2]; I[t + 2] = q; }
        int first = c1, nv = P.Count; var list = moves ? Enumerable.Range(first, nv).Concat(Enumerable.Range(first, nv)).SelectMany(BitConverter.GetBytes).ToArray() : new byte[0]; var r = new byte[0x3e + list.Length + (o + g.Size - h)]; Array.Copy(b, o, r, 0, 0x3a); Bundle.Put(r, 0x3a, list.Length / 4); list.CopyTo(r, 0x3e); int rh = 0x3e + list.Length; Array.Copy(b, h, r, rh, o + g.Size - h);
        int id = B.Where(x => x.Tag == "MatI").Max(x => x.Id) + 1; r[2] = (byte)id; r[3] = (byte)(id >> 8); Bundle.Put(r, 0x22, BitConverter.ToInt32(b, ib.Off)); Bundle.Put(r, 0x26, 0); Bundle.Put(r, 0x2a, I.Count); Bundle.Put(r, 0x2e, I.Count / 3); Array.Copy(BitConverter.GetBytes((float)(nv / (I.Count / 3.0))), 0, r, 0x32, 4); Bundle.Put(r, 0x36, nv);
        for (int q = 0; q < ns; q++) Bundle.Put(r, rh + 20 + 20 * q, BitConverter.ToInt32(r, rh + 12 + 20 * q) == 0 ? (c0 - c1) * 8 : 0);
        Action<int, double> f = (p, v) => Array.Copy(BitConverter.GetBytes((float)v), 0, r, p, 4); if (lit != null) { f(r.Length - 80, lit[0]); f(r.Length - 76, 0); f(r.Length - 72, lit[1]); f(r.Length - 68, 0); } /* out of the housing's baked shadow */ f(r.Length - 32, sc.X); f(r.Length - 28, sc.Y); f(r.Length - 24, sc.Z); f(r.Length - 16, tr.X); f(r.Length - 12, tr.Y); f(r.Length - 8, tr.Z);
        Action<string, int, List<byte[]>> grow = (tag, bid, add) => { var z = Bundle.Read(b).Single(x => x.Tag == tag && x.Id == bid); b = Bundle.Replace(b, x => x.Tag == tag && x.Id == bid, Tail(b, z, add, BitConverter.ToUInt16(b, z.Off + 8))); };
        foreach (var it in new[] { Tuple.Create("MBuf", morph), Tuple.Create("Skin", skin) }) if (it.Item2 >= 0) { var z = Bundle.Read(b).Single(x => x.Tag == it.Item1 && x.Id == it.Item2); int st = BitConverter.ToUInt16(b, z.Off + 8); if (BitConverter.ToInt32(b, z.Off) != c1) { why = "unexpected damage data"; return null; } var from = b; int z0 = z.Off + 16; grow(it.Item1, it.Item2, like.Select(i => { var a = new byte[st]; Array.Copy(from, z0 + (i + s1 / NS) * st, a, 0, st); return a; }).ToList()); }
        grow("IndB", ib.Id, new List<byte[]>(I.Select(i => stride == 4 ? BitConverter.GetBytes(first + i) : BitConverter.GetBytes((ushort)(first + i))))); grow("VerB", v0, a0); grow("VerB", v1, a1);
        B = Bundle.Read(b); var modl = B.Single(x => x.Tag == "Modl"); foreach (int q in new[] { 0, 6 }) { int n = BitConverter.ToUInt16(b, modl.Off + q) + 1; b[modl.Off + q] = (byte)n; b[modl.Off + q + 1] = (byte)(n >> 8); }
        var box = new[] { lo.X, lo.Y, lo.Z, hi.X, hi.Y, hi.Z }.SelectMany(v => BitConverter.GetBytes((float)v)).ToArray(); int mi = B.FindIndex(x => x.Tag == "Mesh") + k, li = B.FindLastIndex(x => x.Tag == "MatI");
        return Bundle.Insert(b, new List<Bundle.Extra> { new Bundle.Extra { After = li, Data = paint, Meta = new Dictionary<string, byte[]> { { "Name", paintName }, { "Id  ", BitConverter.GetBytes(id) } } }, new Bundle.Extra { After = mi, Data = r, Meta = new Dictionary<string, byte[]> { { "BBox", box } } } });
    }
    // Camera displays in the cabin: own-lit picture, and a black rim around a wide one (the centre mirror).
    static byte[] Screens(byte[] b, HashSet<int> mats, float[] rgb, out string why) {
        why = ""; var stock = new Dictionary<int, byte[]>(); foreach (int id in mats) { var x = Bundle.Read(b).Single(q => q.Tag == "MatI" && q.Id == id); var old = new byte[x.Size]; Array.Copy(b, x.Off, old, 0, x.Size); stock[id] = old; b = Bundle.Replace(b, q => q.Tag == "MatI" && q.Id == id, Material.Display(old, rgb)); }
        var centre = new HashSet<int>(stock.Where(q => Regex.IsMatch(Encoding.GetEncoding(28591).GetString(q.Value), @"mirror_center\.materialbin", RegexOptions.IgnoreCase)).Select(q => q.Key));
        for (int k = Bundle.Read(b).Count(q => q.Tag == "Mesh") - 1; k >= 0; k--) {
            var B = Bundle.Read(b); var S = Bones(b, B.First(x => x.Tag == "Skel")); var vb = B.Where(x => x.Tag == "VerB").ToDictionary(x => x.Id, x => x.Off); var ib = B.First(x => x.Tag == "IndB"); int stride = BitConverter.ToUInt16(b, ib.Off + 8); var M = ReadMesh(b, B.Where(x => x.Tag == "Mesh").ElementAt(k), vb); if (!centre.Contains(M.Mat) || M.Count < 3 || M.PS != 8 || !(M.Name.Contains("LODS0") || M.Name.Contains("LOD0"))) continue;
            var W = World(S, M.Bone); Func<int, V3> pos = i => Fwd(new V3(S16(b, M.P0 + i * 8) * M.Sc.X + M.Tr.X, S16(b, M.P0 + i * 8 + 2) * M.Sc.Y + M.Tr.Y, S16(b, M.P0 + i * 8 + 4) * M.Sc.Z + M.Tr.Z), W, 1), nor = i => Fwd(new V3(S16(b, M.P0 + i * 8 + 6), S16(b, M.N0 + i * M.NS), S16(b, M.N0 + i * M.NS + 2)), W, 0).Unit;
            var ix = Enumerable.Range(M.Start, M.Count).Select(i => M.Base + (stride == 4 ? BitConverter.ToInt32(b, ib.Off + 16 + 4 * i) : BitConverter.ToUInt16(b, ib.Off + 16 + 2 * i))).ToArray(); var key = new Dictionary<string, int>(); var pts = new List<V3>(); Func<int, int> weld = i => { var p = pos(i); string t = Math.Round(p.X * 5000) + "/" + Math.Round(p.Y * 5000) + "/" + Math.Round(p.Z * 5000); int q; if (!key.TryGetValue(t, out q)) { key[t] = q = pts.Count; pts.Add(p); } return q; };
            var g = new V3(); foreach (int i in ix) g = g + nor(i); g = g.Unit; var next = new Dictionary<int, int>(); var seen = new HashSet<long>(); var tri = ix.Select(weld).ToArray(); for (int t = 0; t + 2 < tri.Length; t += 3) for (int q = 0; q < 3; q++) seen.Add(((long)tri[t + q] << 32) | (uint)tri[t + (q + 1) % 3]);
            foreach (long q in seen) { int a = (int)(q >> 32), c = (int)(q & 0xffffffff); if (a != c && !seen.Contains(((long)c << 32) | (uint)a)) next[a] = c; } var loops = new List<V3[]>(); while (next.Count > 0) { int a = next.Keys.First(), first = a; var l = new List<V3>(); int c; while (next.TryGetValue(a, out c)) { l.Add(pts[a]); next.Remove(a); a = c; } if (a == first && l.Count > 3) loops.Add(l.ToArray()); }
            if (loops.Count != 1) { why = "display without a rim: outline in " + loops.Count + " pieces"; continue; } string say; var d = AddView(b, k, new Rim(loops, g, 0.005), stock, 0f, out say); if (d != null) { b = d; why = "with a black rim"; } else why = "display without a rim: " + say; }
        return b;
    }
    static V3 Dir(double yaw, double pitch) { yaw *= Math.PI / 180; pitch *= Math.PI / 180; return new V3(Math.Sin(yaw) * Math.Cos(pitch), Math.Sin(pitch), -Math.Cos(yaw) * Math.Cos(pitch)); }
    public static List<Result> Build(string zip, Options opt, byte[] label) {
        string car = Path.GetFileNameWithoutExtension(zip); var res = new List<Result>();
        using (var z = ZipFile.OpenRead(zip)) {
            var parts = z.Entries.Where(e => e.FullName.EndsWith(".modelbin", StringComparison.OrdinalIgnoreCase) && e.FullName.IndexOf("_slod", StringComparison.OrdinalIgnoreCase) < 0).ToList();
            var loc = z.Entries.FirstOrDefault(e => e.FullName.Equals("Locators.xml", StringComparison.OrdinalIgnoreCase)); if (loc == null) return res;
            var seats = new Dictionary<string, V3>(); foreach (Match m in Regex.Matches(Encoding.UTF8.GetString(Get(loc)), "<Name value=\"carLocator_seatCam(LF|RF)\"/>\\s*<SceneTransform([^/]*)/>")) { var v = Regex.Matches(m.Groups[2].Value, "_4[123]=\"([-+\\d.eE]+)\"").Cast<Match>().Select(q => double.Parse(q.Groups[1].Value, CultureInfo.InvariantCulture)).ToArray(); if (v.Length == 3) seats[m.Groups[1].Value] = new V3(v[0], v[1], v[2]); }
            if (seats.Count == 0) return res; V3 lo, hi; string note = ""; string side = opt.Seat;
            V3 hub = new V3(); bool haveHub = false; foreach (var e in parts.Where(q => Regex.IsMatch(q.Name, "^steering(wheel|column)_", RegexOptions.IgnoreCase)).OrderBy(q => q.Name.ToLowerInvariant().Contains("column") ? 1 : 0).ThenBy(q => q.Name.ToLowerInvariant().EndsWith("_a.modelbin") ? 0 : 1).ThenBy(q => q.FullName.Length).Concat(parts.Where(q => q.FullName.IndexOf("interior/", StringComparison.OrdinalIgnoreCase) >= 0).Take(3))) {
                var hb = Get(e); var sk = Bundle.Read(hb).FirstOrDefault(q => q.Tag == "Skel"); if (sk == null) continue; var S0 = Bones(hb, sk); int i0 = S0.FindIndex(q => q.Name.Equals("boneSteeringWheelSpindle", StringComparison.OrdinalIgnoreCase)); if (i0 < 0) continue; var w0 = World(S0, i0); hub = new V3(w0[12], w0[13], w0[14]); haveHub = true; break; }
            double wheel = double.NaN; var sw = parts.FirstOrDefault(e => Regex.IsMatch(e.Name, "^steeringwheel_", RegexOptions.IgnoreCase)) ?? parts.FirstOrDefault(e => Regex.IsMatch(e.Name, "^steeringcolumn_", RegexOptions.IgnoreCase)); if (sw != null && Box(Get(sw), out lo, out hi)) wheel = (lo.X + hi.X) / 2;
            if (side == "auto") { side = double.IsNaN(wheel) ? "LF" : wheel <= 0 ? "LF" : "RF"; if (double.IsNaN(wheel)) note = "no steering wheel found, assumed left"; }
            V3 eye = seats.ContainsKey(side) ? seats[side] : seats.Values.First(); if (!seats.ContainsKey(side)) { if (Math.Sign(eye.X) != (side == "LF" ? -1 : 1)) eye.X = -eye.X; note = "only one seat position, mirrored"; }
            if (!double.IsNaN(wheel) && opt.Seat == "auto" && Math.Abs(wheel) < 0.12) { eye.X = wheel; note = "centre seat"; }
            if (haveHub) eye = new V3(hub.X, Math.Max(eye.Y - 0.08, Math.Min(eye.Y + 0.22, hub.Y + opt.EyeAboveHub)), Math.Max(eye.Z - 0.45, Math.Min(eye.Z + 0.22, hub.Z - opt.EyeBehindHub))); else eye = eye + new V3(0, 0.04, -0.1); eye = eye + new V3(0, opt.EyeUp, opt.EyeForward); V3 seated = eye;
            double half = 0, rear = 0; V3 win = new V3(); double winW = 0; bool haveWin = false;
            foreach (var e in parts.Where(q => Regex.IsMatch(q.Name, @"^(body|fender|quarter|bumperR|rocker|sideskirt|skirt)\w*_a\.modelbin$", RegexOptions.IgnoreCase))) if (Box(Get(e), out lo, out hi)) { half = Math.Max(half, Math.Min(1.4, Math.Max(-lo.X, hi.X))); rear = Math.Min(rear, lo.Z); }
            var we = parts.FirstOrDefault(q => Regex.IsMatch(q.Name, @"^glassR(Int)?_a\.modelbin$", RegexOptions.IgnoreCase)); if (we != null && Box(Get(we), out lo, out hi) && hi.Z < eye.Z) { win = (lo + hi) * 0.5; winW = hi.X - lo.X; haveWin = true; }
            foreach (var e in parts) {
                if (!Regex.IsMatch(e.FullName, "mirror|interior/|/doors/|/hood/|/sideskirts/|/fenders/", RegexOptions.IgnoreCase)) continue; // some cars keep the glass in a door, bonnet, side skirt or fender part
                var b = Get(e); var B = Bundle.Read(b); var mats = new HashSet<int>();
                foreach (var x in B.Where(q => q.Tag == "MatI")) if (Glass.IsMatch(Encoding.GetEncoding(28591).GetString(b, x.Off, x.Size))) mats.Add(x.Id);
                if (mats.Count > 0 && opt.Rear != null && opt.Digital.Contains(car) && (Regex.IsMatch(e.FullName, "interior/", RegexOptions.IgnoreCase) || Regex.IsMatch(Encoding.GetEncoding(28591).GetString(b), @"mirror_left\.materialbin.*mirror_right\.materialbin", RegexOptions.IgnoreCase | RegexOptions.Singleline)) /* the Speedtail keeps both screens in one door part */) { string say; var d = Screens(b, mats, opt.Screen, out say); res.Add(new Result { Car = car, Entry = e.FullName, Mirror = "display", Note = say, Data = d }); continue; }
                Rear rv; if (mats.Count > 0 && opt.Rear != null && !opt.TrueCentre.Contains(car) && opt.Rear.TryGetValue((car + "/" + e.FullName).ToLowerInvariant(), out rv)) { string say; float[] lamp; opt.Light.TryGetValue((car + "/" + e.FullName).ToLowerInvariant(), out lamp); var d = AddRear(b, B, mats, rv, lamp, out say); res.Add(new Result { Car = car, Entry = e.FullName, Mirror = "rear", Note = say, Data = d }); continue; }
                if (mats.Count > 0 && Regex.IsMatch(e.FullName, "interior/", RegexOptions.IgnoreCase) && Regex.IsMatch(Encoding.GetEncoding(28591).GetString(b), @"_fmnext\\specialcase\\mirror_(left|right)\.materialbin", RegexOptions.IgnoreCase)) { res.Add(new Result { Car = car, Entry = e.FullName, Mirror = "", Note = "a camera screen in the real car, left as the game has it" }); continue; }
                if (mats.Count == 0) continue; if (!B.Any(q => q.Tag == "Mesh" && mats.Contains(BitConverter.ToInt16(b, q.Off + 2)) && (Encoding.ASCII.GetString(q.Meta["Name"]).Contains("LODS0") || Encoding.ASCII.GetString(q.Meta["Name"]).Contains("LOD0"))) && e.FullName.IndexOf("interior/", StringComparison.OrdinalIgnoreCase) >= 0) continue; /* the simple cabin seen from far away */ float[] lit; if (!opt.Light.TryGetValue((car + "/" + e.FullName).ToLowerInvariant(), out lit)) { res.Add(new Result { Car = car, Entry = e.FullName, Mirror = "", Note = opt.Rear != null && Regex.IsMatch(e.FullName, "interior/|doorRF_a", RegexOptions.IgnoreCase) /* the Ferrari 512 S has its centre mirror in a door part */ ? "centre mirror keeps the live camera picture only" : "no lit spot known in its shadow map, so the glass would be too dark" }); continue; }
                bool sided = Regex.IsMatch(Encoding.GetEncoding(28591).GetString(b), @"_fmnext\\specialcase\\mirror_(left|right)\.materialbin", RegexOptions.IgnoreCase); var stock = new Dictionary<int, byte[]>(); foreach (int id in mats) { var x = B.Single(q => q.Tag == "MatI" && q.Id == id); var old = new byte[x.Size]; Array.Copy(b, x.Off, old, 0, x.Size); stock[id] = old; b = Bundle.Replace(b, q => q.Tag == "MatI" && q.Id == id, Material.Glass(old, label, opt.Tint)); B = Bundle.Read(b); }
                var S = Bones(b, B.First(x => x.Tag == "Skel")); var vb = B.Where(x => x.Tag == "VerB").ToDictionary(x => x.Id, x => x.Off); var ib = B.First(x => x.Tag == "IndB"); int stride = BitConverter.ToUInt16(b, ib.Off + 8);
                var all = B.Where(x => x.Tag == "Mesh").Select(x => ReadMesh(b, x, vb)).ToList(); Func<Mesh, int[]> idx = m => Enumerable.Range(m.Start, m.Count).Select(i => m.Base + (stride == 4 ? BitConverter.ToInt32(b, ib.Off + 16 + 4 * i) : BitConverter.ToUInt16(b, ib.Off + 16 + 2 * i))).ToArray();
                var other = new HashSet<int>(); foreach (var m in all.Where(q => !mats.Contains(q.Mat) && q.N0 >= 0)) foreach (int i in idx(m)) other.Add(m.N0 + i * m.NS);
                var src = (byte[])b.Clone(); bool changed = false, near = true; var done = new HashSet<int>(); var names = new List<string>(); double turnMax = 0, fovMax = 0; string why = note; bool rough = false, bumpy = false; // glass whose stored surface directions are a mess (two cars): turn all of it
                again:
                foreach (var m in all.Where(q => mats.Contains(q.Mat) && q.Count > 0 && q.N0 >= 0)) {
                    bool top = m.Name.Contains("LODS0") || m.Name.Contains("LOD0"); var I = idx(m); var W = World(S, m.Bone); Func<int, V3> pos = i => Fwd(new V3(S16(src, m.P0 + i * m.PS) * m.Sc.X + m.Tr.X, S16(src, m.P0 + i * m.PS + 2) * m.Sc.Y + m.Tr.Y, S16(src, m.P0 + i * m.PS + 4) * m.Sc.Z + m.Tr.Z), W, 1);
                    Func<int, V3> nor = i => Fwd(new V3(S16(src, m.P0 + i * m.PS + 6), S16(src, m.N0 + i * m.NS), S16(src, m.N0 + i * m.NS + 2)), W, 0).Unit;
                    V3 c = new V3(), g = new V3(); double area = 0; for (int t = 0; t + 2 < I.Length; t += 3) { V3 p = pos(I[t]), q = pos(I[t + 1]), r = pos(I[t + 2]); var k = (q - p).Cross(r - p) * 0.5; double a = k.Len; if (k.Dot(nor(I[t]) + nor(I[t + 1]) + nor(I[t + 2])) < 0) k = k * -1; g = g + k; area += a; c = c + (p + q + r) * (a / 3); }
                    if (g.Len < 0.5 * area) { c = new V3(); g = new V3(); area = 0; for (int t = 0; t + 2 < I.Length; t += 3) { V3 p = pos(I[t]), q = pos(I[t + 1]), r = pos(I[t + 2]); var k = (q - p).Cross(r - p) * 0.5; double a = k.Len; if (k.Dot(nor(I[t]) + nor(I[t + 1]) + nor(I[t + 2])) < 0) k = k * -1; if (k.Dot(p - seated) > 0) continue; g = g + k; area += a; c = c + (p + q + r) * (a / 3); } } // glass with a front and a back: the side towards the driver
                    if (area < 1e-7) continue; c = c * (1 / area); g = g.Unit; var u = I.Distinct().Where(i => nor(i).Dot(g) > (rough ? -2 : 0.82)).ToArray(); if (u.Length < 3) { why = "no flat glass"; if (top) { near = false; bumpy = true; } continue; }
                    if (u.Any(i => other.Contains(m.N0 + i * m.NS))) { why = "glass shares surface points with another part"; if (top) near = false; continue; }
                    bool side2 = Math.Abs(c.X) > (sided ? 0.3 : 0.45); eye = side2 ? seated + new V3(c.X < 0 ? -0.02 : 0.02, 0, 0) : seated; // the head turns a little towards a side mirror
                    var view = c - eye; double D = view.Len; var v0 = view.Unit; if (g.Dot(v0) > -0.05) { why = "glass faces away from the driver"; if (top) near = false; continue; }
                    bool outer = side2; double sgn = c.X < 0 ? -1 : 1; var across = new V3(g.Z, 0, -g.X).Unit; double wmin = u.Min(i => (pos(i) - c).Dot(across)), wmax = u.Max(i => (pos(i) - c).Dot(across)), w = wmax - wmin; double flat = w * Math.Abs(g.Dot(v0)) / D, R, F; V3 aim;
                    if (outer) { R = opt.OuterRadius; F = flat + 2 * w / R; double tangent = half > 0 ? Math.Atan2(Math.Abs(c.X) - half, Math.Max(1, c.Z - rear)) : 0; double[] fix; string key = (car + "/" + e.FullName).ToLowerInvariant(); if (!opt.Aim.TryGetValue(key + (sgn < 0 ? "#l" : "#r"), out fix) && !opt.Aim.TryGetValue(key, out fix)) fix = new double[2]; /* #l, #r: both mirrors in one part */ aim = Dir(sgn * ((F * (0.5 - opt.OuterCarShare) - tangent) * 180 / Math.PI + fix[0]), opt.OuterPitch + fix[1]); }
                    else { aim = haveWin ? (win - c).Unit : Dir(0, -3); double want = haveWin ? 2 * Math.Atan2(winW / 2, (win - c).Len) + opt.CentreMargin * Math.PI / 180 : 30 * Math.PI / 180; want = Math.Min(want, opt.CentreMaxFov * Math.PI / 180); R = want > flat + 0.01 ? Math.Max(0.6, 2 * w / (want - flat)) : 1e6; F = flat + 2 * w / R; }
                    var n0 = (aim - v0).Unit; double turn = Math.Acos(Math.Max(-1, Math.Min(1, n0.Dot(g)))) * 180 / Math.PI; if (aim.Dot(g) < (rough ? 0.4 : 0.1) || turn > (rough ? 60 : 45)) { why = "glass is modelled too far from a usable angle (" + turn.ToString("0") + " degrees)"; if (top) near = false; continue; }
                    foreach (int i in u) { if (!done.Add(m.N0 + i * m.NS)) continue; var d = pos(i) - c; d = d - n0 * d.Dot(n0); var n = Back((n0 + d * (1 / R)).Unit, W).Unit; W16(b, m.P0 + i * m.PS + 6, n.X); W16(b, m.N0 + i * m.NS, n.Y); W16(b, m.N0 + i * m.NS + 2, n.Z); }
                    changed = true; string nm = !outer ? (sided ? "middle" : "centre") : c.X < 0 ? "left" : "right"; if (!names.Contains(nm)) names.Add(nm); turnMax = Math.Max(turnMax, turn); if (m.Name.Contains("LODS0") || fovMax == 0) fovMax = F * 180 / Math.PI;
                }
                if (!rough && bumpy) { rough = true; near = true; changed = false; why = note; done.Clear(); goto again; }
                // The game darkens reflections by a baked shadow map. Mirror glass sits deep in its housing, so it would show only 5-50 % of the light.
                // Third texture coordinate = that map. Four numbers per mesh (x offset, x scale, y offset, y scale): scale 0 puts all of the glass on one lit point.
                foreach (var x in B.Where(q => q.Tag == "Mesh" && mats.Contains(BitConverter.ToInt16(b, q.Off + 2)))) { int at = x.Off + x.Size - 32 - 80 + 32; var to = new[] { lit[0], 0f, lit[1], 0f }; for (int k = 0; k < 4; k++) Array.Copy(BitConverter.GetBytes(to[k]), 0, b, at + 4 * k, 4); }
                var bones = all.Select(q => q.Bone).ToArray(); string stem = (car + "/" + e.FullName).ToLowerInvariant() + "#"; Func<int, Flank> own = i => { Flank q; return opt.Flanks != null && opt.Flanks.TryGetValue(stem + i, out q) ? q : null; }; var shown = new List<int>();
                if (opt.Views != null && changed && near) for (int k = B.Count(q => q.Tag == "Mesh") - 1; k >= 0; k--) { View sv; if (!opt.Views.TryGetValue((car + "/" + e.FullName).ToLowerInvariant() + "#" + k, out sv)) continue; string say; var d = AddView(b, k, sv, stock, opt.ViewBright, out say); if (d != null) { b = d; opt.Seen(1); shown.Add(k); Etching text; if (opt.Etched.Contains(car) && side == "LF" && sv.C.X > 0.3 && (text = Etching.On(sv, own(k))) != null) { string no; var t = AddView(b, k, text, stock, opt.ViewBright * opt.EtchGain, out no); if (t != null) { b = t; opt.Etch(); } else res.Add(new Result { Car = car, Entry = e.FullName, Mirror = "", Note = "no warning text: " + no }); } } else res.Add(new Result { Car = car, Entry = e.FullName, Mirror = "", Note = "side mirror without the live picture: " + say }); }
                foreach (int k in shown) { var fl = own(k); if (fl == null) continue; string say = "its paint was not found"; byte[] d = null; var from = z.GetEntry(fl.Part); if (from != null) { var pb = Get(from); var pm = Bundle.Read(pb).FirstOrDefault(q => q.Tag == "MatI" && q.Id == fl.Paint); if (pm != null) { var raw = new byte[pm.Size]; Array.Copy(pb, pm.Off, raw, 0, pm.Size); d = AddFlank(b, fl, bones[k], raw, pm.Meta["Name"], lit, out say); } }
                    if (d != null) { b = d; opt.Side(); } else res.Add(new Result { Car = car, Entry = e.FullName, Mirror = "", Note = "side mirror without the car's own side: " + say }); }
                res.Add(new Result { Car = car, Entry = e.FullName, Mirror = string.Join("+", names), Note = why, Turn = turnMax, Fov = fovMax, Data = changed && near ? b : null });
            }
        }
        return res;
    }
}
// The game does not draw every part of a car in the driver's view: seats, rear doors or the rear wall can be missing, because nobody could look back.
// The car's part list (.carbin) holds, per part, the views it is drawn in: 1 outside, 2 driver's view, 0x20 driver's view without a steering wheel.
// This switches the driver's views on for the parts named in cabin-parts.csv: the few per car that close a hole. Only parts with a driving detail
// level count (bit 2 of the level mask); up to 0.6.0 the list also named showroom-only parts, which never show on the road. Version 0.4.0 switched on every hidden
// part, far more than the game ever draws in this view, and the game got stuck while loading. Nothing else in the file changes.
public static class Cabin {
    public static Result Build(string zip, HashSet<string> parts) {
        string car = Path.GetFileNameWithoutExtension(zip); if (parts.All(q => !q.StartsWith(car.ToLowerInvariant() + ",", StringComparison.Ordinal))) return null; if (car.IndexOf("_Traffic_", StringComparison.OrdinalIgnoreCase) >= 0) return null;
        using (var z = ZipFile.OpenRead(zip)) {
            var loc = z.Entries.FirstOrDefault(e => e.FullName.Equals("Locators.xml", StringComparison.OrdinalIgnoreCase)); if (loc == null || Encoding.UTF8.GetString(Car.Get(loc)).IndexOf("carLocator_seatCam", StringComparison.Ordinal) < 0) return null;
            var list = z.Entries.Where(e => e.FullName.IndexOf('/') < 0 && e.FullName.EndsWith(".carbin", StringComparison.OrdinalIgnoreCase)).ToList(); if (list.Count != 1) return null;
            var b = Car.Get(list[0]); int n = 0, seen = 0; var text = Encoding.GetEncoding(28591).GetString(b);
            for (int end = text.IndexOf(".modelbin", StringComparison.OrdinalIgnoreCase); end >= 0; end = text.IndexOf(".modelbin", end + 1, StringComparison.OrdinalIgnoreCase)) {
                // length, path, 16 floats, 2 bytes of detail levels, length, bone name, 3 bytes, views
                int e = end + 9, start = -1; for (int k = 20; k < 260 && e - k >= 4; k++) if (BitConverter.ToInt32(b, e - k - 4) == k) { start = e - k; break; }
                if (start < 0 || e + 70 > b.Length) continue; int bone = BitConverter.ToInt32(b, e + 66); if (bone < 0 || bone > 64 || e + 74 + bone > b.Length) continue;
                string path = text.Substring(start, e - start).ToLowerInvariant(); int cut = path.LastIndexOf("\\scene\\", StringComparison.Ordinal); if (cut < 0) continue; path = path.Substring(cut + 7).Replace('\\', '/'); seen++;
                int at = e + 73 + bone; if ((b[at] & 1) == 0 || (b[at] & 0x22) == 0x22 || !parts.Contains(car.ToLowerInvariant() + "," + path)) continue; b[at] |= 0x22; n++;
            }
            if (seen < 10 || n == 0) return null; return new Result { Car = car, Entry = list[0].FullName, Mirror = "cabin", Data = b, Note = n + " parts" };
        }
    }
}
// A loose part list makes it refuse the car and show a plain stand-in car instead. A changed part list has to sit inside a whole car
// package. This copies the player's own package byte for byte and swaps the given files, in the game's own layout: every file starts on a 4096-byte
// boundary, and extra field 0x1123 holds that position in the index.
public static class Package {
    public static byte[] Build(string zip, Dictionary<string, byte[]> swap) {
        var a = File.ReadAllBytes(zip); int e = a.Length - 22; if (BitConverter.ToUInt32(a, e) != 0x06054b50) throw new InvalidDataException("unexpected package ending");
        int n = BitConverter.ToUInt16(a, e + 10), cd = BitConverter.ToInt32(a, e + 16), used = 0; var o = new MemoryStream(a.Length + (1 << 20)); var index = new MemoryStream();
        for (int i = 0; i < n; i++) {
            if (BitConverter.ToUInt32(a, cd) != 0x02014b50) throw new InvalidDataException("unexpected package index");
            int nl = BitConverter.ToUInt16(a, cd + 28), xl = BitConverter.ToUInt16(a, cd + 30), cl = BitConverter.ToUInt16(a, cd + 32), at = BitConverter.ToInt32(a, cd + 42), size = BitConverter.ToInt32(a, cd + 20);
            if (xl != 8 || BitConverter.ToUInt32(a, cd + 46 + nl) != 0x00041123) throw new InvalidDataException("unexpected package layout");
            string name = Encoding.UTF8.GetString(a, cd + 46, nl); int data = BitConverter.ToInt32(a, cd + 46 + nl + 4); var c = new byte[46 + nl + xl + cl]; Array.Copy(a, cd, c, 0, c.Length); cd += c.Length;
            var h = new byte[30 + nl]; Array.Copy(a, at, h, 0, h.Length); byte[] fresh; if (swap.TryGetValue(name, out fresh)) { used++;
                foreach (var t in new[] { Tuple.Create(h, 8), Tuple.Create(c, 10) }) { t.Item1[t.Item2] = 0; t.Item1[t.Item2 + 1] = 0; Bundle.Put(t.Item1, t.Item2 + 6, (int)Material.Crc(fresh)); Bundle.Put(t.Item1, t.Item2 + 10, fresh.Length); Bundle.Put(t.Item1, t.Item2 + 14, fresh.Length); } }
            int start = (int)o.Position, to = (start + 30 + nl + 4 + 4095) / 4096 * 4096, pad = to - start - 30 - nl; h[28] = (byte)pad; h[29] = (byte)(pad >> 8); o.Write(h, 0, h.Length);
            var x = new byte[pad]; x[0] = 0x23; x[1] = 0x11; x[2] = (byte)(pad - 4); x[3] = (byte)((pad - 4) >> 8); o.Write(x, 0, pad); if (fresh != null) o.Write(fresh, 0, fresh.Length); else o.Write(a, data, size);
            Bundle.Put(c, 42, start); Bundle.Put(c, 46 + nl + 4, to); index.Write(c, 0, c.Length);
        }
        if (used != swap.Count) throw new InvalidDataException("a changed file is not in the package"); int where = (int)o.Position; index.WriteTo(o);
        var end = new byte[22]; Array.Copy(a, e, end, 0, 22); Bundle.Put(end, 12, (int)index.Length); Bundle.Put(end, 16, where); o.Write(end, 0, 22); return o.ToArray();
    }
}
public class Made { public string Path, Sha256, Mirror; public long Bytes; }
// Builds many cars in the background so the script can show progress. First run lists; a second run with Want writes exactly that list.
public class Batch {
    public int Done, Total; public volatile bool Finished; public List<Made> Files = new List<Made>(); public List<string> Notes = new List<string>(), Loose = new List<string>();
    public const string Temp = ".realmirrors-part";
    public static string Sha(byte[] d) { using (var s = SHA256.Create()) return BitConverter.ToString(s.ComputeHash(d)).Replace("-", ""); }
    static byte[] Label(string materials) { using (var z = ZipFile.OpenRead(materials)) using (var s = z.GetEntry("_fmnext/label/label_ch1.materialbin").Open()) { var m = new MemoryStream(); s.CopyTo(m); return m.ToArray(); } }
    public static Batch Start(string materials, string[] zips, string root, Options opt, string mode, System.Collections.IDictionary want) {
        var r = new Batch { Total = zips.Length }; var label = Label(materials);
        var t = new Thread(() => {
            try { Parallel.ForEach(zips, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Math.Min(12, Environment.ProcessorCount)) }, zip => { try { r.One(zip, root, opt, mode, want, label); } catch (Exception e) { r.Note(Path.GetFileNameWithoutExtension(zip) + ": " + e.Message); } Interlocked.Increment(ref r.Done); }); }
            catch (Exception e) { r.Note(e.Message); }
            Action<string, string, string, float[]> shared = (what, e, setting, rgb) => { if (rgb != null) try { byte[] g; using (var z = ZipFile.OpenRead(materials)) g = Car.Get(z.GetEntry(e)); r.Put("_library\\materials\\" + e.Replace('/', '\\'), root, "window", Material.Shade(g, setting, rgb), want); } catch (Exception x) { r.Note(what + ": " + x.Message); } };
            shared("side window glass", "_fmnext/glass/glass_window_side.materialbin", "GlassColorColorParam", opt.Window); shared("centre mirror picture", "_fmnext/specialcase/mirror_center.materialbin", "TintColorParam", opt.Centre);
            r.Files.Sort((a, b) => string.CompareOrdinal(a.Path, b.Path)); r.Notes.Sort(string.CompareOrdinal); r.Finished = true;
        }); t.IsBackground = true; t.Start(); return r;
    }
    void Note(string s) { lock (Notes) Notes.Add(s); }
    void One(string zip, string root, Options opt, string mode, System.Collections.IDictionary want, byte[] label) {
        var made = opt.Glass ? Car.Build(zip, opt, label) : new List<Result>(); // A whole package would hide files another mod keeps for this car, so such a car gets no cabin. (Our own earlier files are gone by now.)
        string own = Path.Combine(root, Path.GetFileNameWithoutExtension(zip)); bool loose = opt.Cabin && Directory.Exists(own) && Directory.EnumerateFiles(own, "*", SearchOption.AllDirectories).Any();
        if (opt.Cabin) { var c = Cabin.Build(zip, opt.Parts); if (c != null) { if (!loose) made.Add(c); else if (want == null) lock (Loose) Loose.Add(c.Car); } }
        Func<Result, bool> skip = x => x.Mirror != "cabin" && x.Mirror != "rear" && x.Mirror != "display" && ((mode == "Side" && !(x.Mirror == "centre" && opt.TrueCentre.Contains(x.Car)) && (x.Mirror.Contains("centre") || x.Entry.IndexOf("/interior/", StringComparison.OrdinalIgnoreCase) >= 0)) /* some cars show camera mirrors on dashboard screens */ || (mode == "Centre" && x.Mirror != "centre"));
        if (made.Any(x => x.Mirror == "cabin")) { var put = made.Where(x => x.Data != null && !skip(x)).ToList(); made.RemoveAll(x => x.Data != null); made.Add(new Result { Car = made.Count > 0 ? made[0].Car : put[0].Car, Entry = null, Mirror = "cabin", Data = Package.Build(zip, put.ToDictionary(x => x.Entry, x => x.Data)), Note = "" }); }
        foreach (var x in made) {
            if (x.Data == null) { if (want == null) Note(x.Car + ": " + Path.GetFileName(x.Entry) + ": " + x.Note); continue; }
            if (skip(x)) continue;
            Put(x.Entry == null ? x.Car + ".zip" : x.Car + "\\" + x.Entry.Replace('/', '\\'), root, x.Mirror, x.Data, want);
        }
    }
    void Put(string rel, string root, string kind, byte[] data, System.Collections.IDictionary want) {
            string p = Path.Combine(root, rel), sha = Sha(data);
            if (want == null) { if (File.Exists(p)) { Note(rel + ": another mod already has this file, left alone"); return; } }
            else { if (!want.Contains(rel) || (string)want[rel] != sha) return; Directory.CreateDirectory(Path.GetDirectoryName(p)); File.WriteAllBytes(p + Temp, data); File.Move(p + Temp, p); } // a half-written file never gets the real name, and an existing file is never replaced
            lock (Files) Files.Add(new Made { Path = rel, Sha256 = sha, Mirror = kind, Bytes = data.Length });
    }
}
}
