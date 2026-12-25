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
public class Result { public string Car, Entry, Mirror, Note; public double Turn, Fov; public byte[] Data; public uint Crc; }
public class Options { public bool Cabin = true, Glass = true; public HashSet<string> Parts = new HashSet<string>(); public void LoadParts(string f, string[] cars) { foreach (var l in File.ReadAllLines(f).Skip(1)) if (l.Length > 0 && (cars == null || cars.Length == 0 || cars.Contains(l.Split(',')[0], StringComparer.OrdinalIgnoreCase))) Parts.Add(l.Trim()); }
    public double OuterRadius = 1.4, OuterCarShare = 0.15, OuterPitch = -1.5, CentreMargin = 4, CentreMaxFov = 40, EyeUp = 0, EyeForward = 0; public float Tint = 1f; public string Seat = "auto"; public Dictionary<string, float[]> Light = new Dictionary<string, float[]>();
    public void LoadLight(string file) { foreach (var l in File.ReadLines(file)) { var c = l.Split(','); if (l.StartsWith("#") || c.Length < 3) continue; Light[c[0]] = new[] { float.Parse(c[1], CultureInfo.InvariantCulture), float.Parse(c[2], CultureInfo.InvariantCulture) }; } } }
public static class Car {
    static readonly Regex Glass = new Regex(@"_fmnext\\specialcase\\mirror_(left|right|center)\.materialbin", RegexOptions.IgnoreCase);
    class Skel { public int Parent; public double[] M; }
    static List<Skel> Bones(byte[] b, Blob s) { int o = s.Off, n = BitConverter.ToUInt16(b, o); o += 2; var r = new List<Skel>(); for (int i = 0; i < n; i++) { o += 4 + BitConverter.ToInt32(b, o); var k = new Skel { Parent = BitConverter.ToInt16(b, o), M = new double[16] }; o += 6; for (int j = 0; j < 16; j++, o += 4) k.M[j] = BitConverter.ToSingle(b, o); r.Add(k); } return r; }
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
    static V3 Dir(double yaw, double pitch) { yaw *= Math.PI / 180; pitch *= Math.PI / 180; return new V3(Math.Sin(yaw) * Math.Cos(pitch), Math.Sin(pitch), -Math.Cos(yaw) * Math.Cos(pitch)); }
    public static List<Result> Build(string zip, Options opt, byte[] label) {
        string car = Path.GetFileNameWithoutExtension(zip); var res = new List<Result>();
        using (var z = ZipFile.OpenRead(zip)) {
            var parts = z.Entries.Where(e => e.FullName.EndsWith(".modelbin", StringComparison.OrdinalIgnoreCase) && e.FullName.IndexOf("_slod", StringComparison.OrdinalIgnoreCase) < 0).ToList();
            var loc = z.Entries.FirstOrDefault(e => e.FullName.Equals("Locators.xml", StringComparison.OrdinalIgnoreCase)); if (loc == null) return res;
            var seats = new Dictionary<string, V3>(); foreach (Match m in Regex.Matches(Encoding.UTF8.GetString(Get(loc)), "<Name value=\"carLocator_seatCam(LF|RF)\"/>\\s*<SceneTransform([^/]*)/>")) { var v = Regex.Matches(m.Groups[2].Value, "_4[123]=\"([-+\\d.eE]+)\"").Cast<Match>().Select(q => double.Parse(q.Groups[1].Value, CultureInfo.InvariantCulture)).ToArray(); if (v.Length == 3) seats[m.Groups[1].Value] = new V3(v[0], v[1], v[2]); }
            if (seats.Count == 0) return res; V3 lo, hi; string note = ""; string side = opt.Seat;
            double wheel = double.NaN; var sw = parts.FirstOrDefault(e => Regex.IsMatch(e.Name, "^steeringwheel_", RegexOptions.IgnoreCase)) ?? parts.FirstOrDefault(e => Regex.IsMatch(e.Name, "^steeringcolumn_", RegexOptions.IgnoreCase)); if (sw != null && Box(Get(sw), out lo, out hi)) wheel = (lo.X + hi.X) / 2;
            if (side == "auto") { side = double.IsNaN(wheel) ? "LF" : wheel <= 0 ? "LF" : "RF"; if (double.IsNaN(wheel)) note = "no steering wheel found, assumed left"; }
            V3 eye = seats.ContainsKey(side) ? seats[side] : seats.Values.First(); if (!seats.ContainsKey(side)) { if (Math.Sign(eye.X) != (side == "LF" ? -1 : 1)) eye.X = -eye.X; note = "only one seat position, mirrored"; }
            if (!double.IsNaN(wheel) && opt.Seat == "auto" && Math.Abs(wheel) < 0.12) { eye.X = wheel; note = "centre seat"; }
            eye = eye + new V3(0, opt.EyeUp, opt.EyeForward);
            double half = 0, rear = 0; V3 win = new V3(); double winW = 0; bool haveWin = false;
            foreach (var e in parts.Where(q => Regex.IsMatch(q.Name, @"^(body|fender|quarter|bumperR|rocker|sideskirt|skirt)\w*_a\.modelbin$", RegexOptions.IgnoreCase))) if (Box(Get(e), out lo, out hi)) { half = Math.Max(half, Math.Min(1.4, Math.Max(-lo.X, hi.X))); rear = Math.Min(rear, lo.Z); }
            var we = parts.FirstOrDefault(q => Regex.IsMatch(q.Name, @"^glassR(Int)?_a\.modelbin$", RegexOptions.IgnoreCase)); if (we != null && Box(Get(we), out lo, out hi) && hi.Z < eye.Z) { win = (lo + hi) * 0.5; winW = hi.X - lo.X; haveWin = true; }
            foreach (var e in parts) {
                if (!Regex.IsMatch(e.FullName, "mirror|interior/", RegexOptions.IgnoreCase)) continue;
                var b = Get(e); var B = Bundle.Read(b); var mats = new HashSet<int>();
                foreach (var x in B.Where(q => q.Tag == "MatI")) if (Glass.IsMatch(Encoding.GetEncoding(28591).GetString(b, x.Off, x.Size))) mats.Add(x.Id);
                if (mats.Count == 0) continue; float[] lit; if (!opt.Light.TryGetValue((car + "/" + e.FullName).ToLowerInvariant(), out lit)) { res.Add(new Result { Car = car, Entry = e.FullName, Mirror = "", Note = "no lit spot known in its shadow map, so the glass would be too dark" }); continue; }
                foreach (int id in mats) { var x = B.Single(q => q.Tag == "MatI" && q.Id == id); var old = new byte[x.Size]; Array.Copy(b, x.Off, old, 0, x.Size); b = Bundle.Replace(b, q => q.Tag == "MatI" && q.Id == id, Material.Glass(old, label, opt.Tint)); B = Bundle.Read(b); }
                var S = Bones(b, B.First(x => x.Tag == "Skel")); var vb = B.Where(x => x.Tag == "VerB").ToDictionary(x => x.Id, x => x.Off); var ib = B.First(x => x.Tag == "IndB"); int stride = BitConverter.ToUInt16(b, ib.Off + 8);
                var all = B.Where(x => x.Tag == "Mesh").Select(x => ReadMesh(b, x, vb)).ToList(); Func<Mesh, int[]> idx = m => Enumerable.Range(m.Start, m.Count).Select(i => m.Base + (stride == 4 ? BitConverter.ToInt32(b, ib.Off + 16 + 4 * i) : BitConverter.ToUInt16(b, ib.Off + 16 + 2 * i))).ToArray();
                var other = new HashSet<int>(); foreach (var m in all.Where(q => !mats.Contains(q.Mat) && q.N0 >= 0)) foreach (int i in idx(m)) other.Add(m.N0 + i * m.NS);
                var src = (byte[])b.Clone(); bool changed = false, near = true; var done = new HashSet<int>(); var names = new List<string>(); double turnMax = 0, fovMax = 0; string why = note;
                foreach (var m in all.Where(q => mats.Contains(q.Mat) && q.Count > 0 && q.N0 >= 0)) {
                    bool top = m.Name.Contains("LODS0") || m.Name.Contains("LOD0"); var I = idx(m); var W = World(S, m.Bone); Func<int, V3> pos = i => Fwd(new V3(S16(src, m.P0 + i * m.PS) * m.Sc.X + m.Tr.X, S16(src, m.P0 + i * m.PS + 2) * m.Sc.Y + m.Tr.Y, S16(src, m.P0 + i * m.PS + 4) * m.Sc.Z + m.Tr.Z), W, 1);
                    Func<int, V3> nor = i => Fwd(new V3(S16(src, m.P0 + i * m.PS + 6), S16(src, m.N0 + i * m.NS), S16(src, m.N0 + i * m.NS + 2)), W, 0).Unit;
                    V3 c = new V3(), g = new V3(); double area = 0; for (int t = 0; t + 2 < I.Length; t += 3) { V3 p = pos(I[t]), q = pos(I[t + 1]), r = pos(I[t + 2]); var k = (q - p).Cross(r - p) * 0.5; double a = k.Len; if (k.Dot(nor(I[t]) + nor(I[t + 1]) + nor(I[t + 2])) < 0) k = k * -1; g = g + k; area += a; c = c + (p + q + r) * (a / 3); }
                    if (area < 1e-7) continue; c = c * (1 / area); g = g.Unit; var u = I.Distinct().Where(i => nor(i).Dot(g) > 0.82).ToArray(); if (u.Length < 3) { why = "no flat glass"; if (top) near = false; continue; }
                    if (u.Any(i => other.Contains(m.N0 + i * m.NS))) { why = "glass shares surface points with another part"; if (top) near = false; continue; }
                    var view = c - eye; double D = view.Len; var v0 = view.Unit; if (g.Dot(v0) > -0.05) { why = "glass faces away from the driver"; if (top) near = false; continue; }
                    bool outer = Math.Abs(c.X) > 0.45; double sgn = c.X < 0 ? -1 : 1; var across = new V3(g.Z, 0, -g.X).Unit; double wmin = u.Min(i => (pos(i) - c).Dot(across)), wmax = u.Max(i => (pos(i) - c).Dot(across)), w = wmax - wmin; double flat = w * Math.Abs(g.Dot(v0)) / D, R, F; V3 aim;
                    if (outer) { R = opt.OuterRadius; F = flat + 2 * w / R; double tangent = half > 0 ? Math.Atan2(Math.Abs(c.X) - half, Math.Max(1, c.Z - rear)) : 0; aim = Dir(sgn * ((F * (0.5 - opt.OuterCarShare) - tangent) * 180 / Math.PI), opt.OuterPitch); }
                    else { aim = haveWin ? (win - c).Unit : Dir(0, -3); double want = haveWin ? 2 * Math.Atan2(winW / 2, (win - c).Len) + opt.CentreMargin * Math.PI / 180 : 30 * Math.PI / 180; want = Math.Min(want, opt.CentreMaxFov * Math.PI / 180); R = want > flat + 0.01 ? Math.Max(0.6, 2 * w / (want - flat)) : 1e6; F = flat + 2 * w / R; }
                    var n0 = (aim - v0).Unit; double turn = Math.Acos(Math.Max(-1, Math.Min(1, n0.Dot(g)))) * 180 / Math.PI; if (aim.Dot(g) < 0.1 || turn > 45) { why = "glass is modelled too far from a usable angle (" + turn.ToString("0") + " degrees)"; if (top) near = false; continue; }
                    foreach (int i in u) { if (!done.Add(m.N0 + i * m.NS)) continue; var d = pos(i) - c; d = d - n0 * d.Dot(n0); var n = Back((n0 + d * (1 / R)).Unit, W).Unit; W16(b, m.P0 + i * m.PS + 6, n.X); W16(b, m.N0 + i * m.NS, n.Y); W16(b, m.N0 + i * m.NS + 2, n.Z); }
                    changed = true; string nm = !outer ? "centre" : c.X < 0 ? "left" : "right"; if (!names.Contains(nm)) names.Add(nm); turnMax = Math.Max(turnMax, turn); if (m.Name.Contains("LODS0") || fovMax == 0) fovMax = F * 180 / Math.PI;
                }
                // The game darkens reflections by a baked shadow map. Mirror glass sits deep in its housing, so it would show only 5-50 % of the light.
                // Third texture coordinate = that map. Four numbers per mesh (x offset, x scale, y offset, y scale): scale 0 puts all of the glass on one lit point.
                foreach (var x in B.Where(q => q.Tag == "Mesh" && mats.Contains(BitConverter.ToInt16(b, q.Off + 2)))) { int at = x.Off + x.Size - 32 - 80 + 32; var to = new[] { lit[0], 0f, lit[1], 0f }; for (int k = 0; k < 4; k++) Array.Copy(BitConverter.GetBytes(to[k]), 0, b, at + 4 * k, 4); }
                res.Add(new Result { Car = car, Entry = e.FullName, Mirror = string.Join("+", names), Note = why, Turn = turnMax, Fov = fovMax, Data = changed && near ? b : null });
            }
        }
        return res;
    }
}
// The game does not draw every part of a car in the driver's view: seats, rear doors or the rear wall can be missing, because nobody could look back.
// The car's part list (.carbin) holds, per part, the views it is drawn in: 1 outside, 2 driver's view, 0x20 driver's view without a steering wheel.
// This switches the driver's views on for the parts named in cabin-parts.csv: the few per car that close a hole. Version 0.4.0 switched on every hidden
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
    public int Done, Total; public volatile bool Finished; public List<Made> Files = new List<Made>(); public List<string> Notes = new List<string>();
    public const string Temp = ".realmirrors-part";
    public static string Sha(byte[] d) { using (var s = SHA256.Create()) return BitConverter.ToString(s.ComputeHash(d)).Replace("-", ""); }
    static byte[] Label(string materials) { using (var z = ZipFile.OpenRead(materials)) using (var s = z.GetEntry("_fmnext/label/label_ch1.materialbin").Open()) { var m = new MemoryStream(); s.CopyTo(m); return m.ToArray(); } }
    public static Batch Start(string materials, string[] zips, string root, Options opt, string mode, System.Collections.IDictionary want) {
        var r = new Batch { Total = zips.Length }; var label = Label(materials);
        var t = new Thread(() => {
            try { Parallel.ForEach(zips, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Math.Min(12, Environment.ProcessorCount)) }, zip => { try { r.One(zip, root, opt, mode, want, label); } catch (Exception e) { r.Note(Path.GetFileNameWithoutExtension(zip) + ": " + e.Message); } Interlocked.Increment(ref r.Done); }); }
            catch (Exception e) { r.Note(e.Message); }
            r.Files.Sort((a, b) => string.CompareOrdinal(a.Path, b.Path)); r.Notes.Sort(string.CompareOrdinal); r.Finished = true;
        }); t.IsBackground = true; t.Start(); return r;
    }
    void Note(string s) { lock (Notes) Notes.Add(s); }
    void One(string zip, string root, Options opt, string mode, System.Collections.IDictionary want, byte[] label) {
        var made = opt.Glass ? Car.Build(zip, opt, label) : new List<Result>(); if (opt.Cabin) { var c = Cabin.Build(zip, opt.Parts); if (c != null) made.Add(c); }
        Func<Result, bool> skip = x => x.Mirror != "cabin" && ((mode == "Side" && (x.Mirror.Contains("centre") || x.Entry.IndexOf("/interior/", StringComparison.OrdinalIgnoreCase) >= 0)) /* some cars show camera mirrors on dashboard screens */ || (mode == "Centre" && x.Mirror != "centre"));
        if (made.Any(x => x.Mirror == "cabin")) { var put = made.Where(x => x.Data != null && !skip(x)).ToList(); made.RemoveAll(x => x.Data != null); made.Add(new Result { Car = made.Count > 0 ? made[0].Car : put[0].Car, Entry = null, Mirror = "cabin", Data = Package.Build(zip, put.ToDictionary(x => x.Entry, x => x.Data)), Note = "" }); }
        foreach (var x in made) {
            if (x.Data == null) { if (want == null) Note(x.Car + ": " + Path.GetFileName(x.Entry) + ": " + x.Note); continue; }
            if (skip(x)) continue;
            string rel = x.Entry == null ? x.Car + ".zip" : x.Car + "\\" + x.Entry.Replace('/', '\\'), p = Path.Combine(root, rel), sha = Sha(x.Data);
            if (want == null) { if (File.Exists(p)) { Note(rel + ": another mod already has this file, left alone"); continue; } }
            else { if (!want.Contains(rel) || (string)want[rel] != sha) continue; Directory.CreateDirectory(Path.GetDirectoryName(p)); File.WriteAllBytes(p + Temp, x.Data); File.Move(p + Temp, p); } // a half-written file never gets the real name, and an existing file is never replaced
            lock (Files) Files.Add(new Made { Path = rel, Sha256 = sha, Mirror = x.Mirror, Bytes = x.Data.Length });
        }
    }
}
}
