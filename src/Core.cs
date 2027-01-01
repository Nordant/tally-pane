// Time keeping: timers, days and the data file. No user interface, no network.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace TallyPane
{
    public sealed class TimerInfo
    {
        public int Id;
        public string Name;
        public int Color;     // palette index, 0..8
        public int Order;     // position on the widget
        public bool Active;   // false: deleted, but its time is kept
    }

    /// All timers (deleted ones too, in Excel column order) and the time per day.
    public sealed class Journal
    {
        public const int MaxActive = 9, MaxName = 30;
        public readonly List<TimerInfo> Timers = new List<TimerInfo>();
        public readonly SortedDictionary<DateTime, Dictionary<int, long>> Days = new SortedDictionary<DateTime, Dictionary<int, long>>();

        /// What a fresh install starts with.
        public static Journal Default()
        {
            Journal j = new Journal();
            string error;
            j.Create("Timer", out error);
            return j;
        }

        public TimerInfo ById(int id) { return Timers.Find(delegate(TimerInfo t) { return t.Id == id; }); }

        /// Timers on the widget, in display order.
        public List<TimerInfo> Active()
        {
            List<TimerInfo> a = Timers.FindAll(delegate(TimerInfo t) { return t.Active; });
            a.Sort(delegate(TimerInfo x, TimerInfo y) { return x.Order.CompareTo(y.Order); });
            return a;
        }

        public long Get(DateTime day, int id)
        {
            Dictionary<int, long> d;
            long v;
            return Days.TryGetValue(day.Date, out d) && d.TryGetValue(id, out v) ? v : 0;
        }

        public void Put(DateTime day, int id, long ms)
        {
            day = day.Date;
            Dictionary<int, long> d;
            if (!Days.TryGetValue(day, out d))
            {
                if (ms <= 0) return;
                Days[day] = d = new Dictionary<int, long>();
            }
            if (ms > 0) d[id] = ms; else d.Remove(id);
            if (d.Count == 0) Days.Remove(day);
        }

        /// Day total in ms; every timer is cut to whole seconds, as on screen.
        public long DayTotal(DateTime day)
        {
            Dictionary<int, long> d;
            long sum = 0;
            if (Days.TryGetValue(day.Date, out d)) foreach (long v in d.Values) sum += v / 1000 * 1000;
            return sum;
        }

        public void Usage(int id, out long ms, out int days)
        {
            ms = 0; days = 0;
            foreach (Dictionary<int, long> d in Days.Values)
            {
                long v;
                if (d.TryGetValue(id, out v) && v >= 1000) { ms += v / 1000 * 1000; days++; }
            }
        }

        // ---------- names ----------

        /// Removes extra spaces and unprintable characters.
        public static string Clean(string name)
        {
            StringBuilder sb = new StringBuilder();
            name = name ?? "";
            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];
                if (char.IsHighSurrogate(c) && i + 1 < name.Length && char.IsLowSurrogate(name[i + 1]))
                {
                    if (sb.Length + 2 > MaxName) break;
                    sb.Append(c).Append(name[++i]);
                    continue;
                }
                if (char.IsSurrogate(c) || c == '\uFFFE' || c == '\uFFFF') continue;
                if (char.IsWhiteSpace(c) || char.IsControl(c))
                {
                    if (sb.Length > 0 && sb[sb.Length - 1] != ' ') sb.Append(' ');
                }
                else sb.Append(c);
                if (sb.Length >= MaxName) break;
            }
            return sb.ToString().Trim();
        }

        static string Key(string name)
        {
            return Clean(name).ToUpperInvariant().Replace('\u2019', '\'').Replace('\u02BC', '\'').Replace('`', '\'');
        }

        TimerInfo ByName(string name)
        {
            string key = Key(name);
            return Timers.Find(delegate(TimerInfo t) { return Key(t.Name) == key; });
        }

        // ---------- actions ----------

        int FreeColor(int wanted)
        {
            bool[] used = new bool[MaxActive];
            foreach (TimerInfo t in Active()) used[t.Color] = true;
            if (wanted >= 0 && !used[wanted]) return wanted;
            for (int i = 0; i < used.Length; i++) if (!used[i]) return i;
            return 0;
        }

        /// Adds a timer. If one with this name was deleted earlier, brings it back with its history.
        public TimerInfo Create(string name, out string error)
        {
            error = null;
            name = Clean(name);
            List<TimerInfo> active = Active();
            TimerInfo t = name.Length == 0 ? null : ByName(name);
            if (name.Length == 0) error = Lang.T("Enter a timer name.");
            else if (t != null && t.Active) error = string.Format(Lang.T("Timer \"{0}\" already exists."), t.Name);
            else if (active.Count >= MaxActive) error = string.Format(Lang.T("{0} timers is the maximum"), MaxActive) + ".";
            if (error != null) return null;
            int order = active.Count == 0 ? 0 : active[active.Count - 1].Order + 1;
            if (t == null)
            {
                int id = 1;
                foreach (TimerInfo x in Timers) id = Math.Max(id, x.Id + 1);
                t = new TimerInfo();
                t.Id = id; t.Color = FreeColor(-1);
                Timers.Add(t);
            }
            else t.Color = FreeColor(t.Color);
            t.Name = name; t.Order = order; t.Active = true;
            return t;
        }

        /// Returns an error message or null.
        public string Rename(int id, string name)
        {
            name = Clean(name);
            if (name.Length == 0) return Lang.T("Enter a timer name.");
            TimerInfo other = ByName(name);
            if (other != null && other.Id != id)
                return other.Active ? string.Format(Lang.T("Timer \"{0}\" already exists."), other.Name)
                    : Lang.T("A deleted timer with history has this name. To continue it, add a timer with this name using +.");
            ById(id).Name = name;
            return null;
        }

        /// Takes the timer off the widget. Its time is kept; a timer without any time disappears completely.
        public void Delete(int id)
        {
            long ms; int days;
            Usage(id, out ms, out days);
            if (days == 0) Erase(id); else ById(id).Active = false;
        }

        /// Erases the timer together with all its history.
        public void Erase(int id)
        {
            foreach (DateTime d in new List<DateTime>(Days.Keys)) Put(d, id, 0);
            Timers.Remove(ById(id));
        }
    }

    /// Counts the time. Clocks are passed in, which keeps the logic testable.
    public sealed class Tracker
    {
        // A longer gap between two checks means the computer was asleep: that time is not counted.
        public const long MaxGapMs = 60000;
        public const long MaxSleepMs = 3000;
        public const int None = 0;

        public readonly Journal Journal;
        readonly Func<DateTime> now;
        readonly Func<long> mono;   // ms, keeps going during sleep
        readonly Func<long> awake;  // ms, stops during sleep
        long lastMono, lastAwake;
        DateTime lastDate;

        public int Running { get; private set; }
        public DateTime Today { get { return lastDate; } }
        public event Action DayChanged;

        public Tracker(Journal journal, Func<DateTime> now, Func<long> mono, Func<long> awake)
        {
            Journal = journal; this.now = now; this.mono = mono; this.awake = awake;
            lastMono = mono(); lastAwake = awake(); lastDate = now().Date;
        }

        public long Get(DateTime day, int id) { return Journal.Get(day, id); }

        void Add(DateTime day, long ms) { if (ms > 0) Journal.Put(day, Running, Journal.Get(day, Running) + ms); }

        /// Adds the time since the previous check. Returns true if the timer stopped because of sleep.
        public bool Advance()
        {
            long m = mono(), a = awake();
            DateTime n = now();
            bool slept = false;
            if (Running != None)
            {
                long d = m - lastMono;
                long asleep = d - (a - lastAwake);
                if (d > MaxGapMs || asleep > MaxSleepMs) { Running = None; slept = true; }
                else if (n.Date == lastDate) Add(lastDate, d);
                else
                {
                    long after = Math.Min(d, (long)n.TimeOfDay.TotalMilliseconds);
                    Add(lastDate, d - after);
                    Add(n.Date, after);
                }
            }
            lastMono = m; lastAwake = a;
            if (n.Date != lastDate)
            {
                lastDate = n.Date;
                if (DayChanged != null) DayChanged();
            }
            return slept;
        }

        public void Start(int id) { Advance(); Running = id; }
        public void Pause() { Advance(); Running = None; }
        public void Set(DateTime day, int id, long ms) { Advance(); Journal.Put(day, id, ms); }

        public void Delete(int id) { Advance(); if (Running == id) Running = None; Journal.Delete(id); }
        public void Erase(int id) { Advance(); if (Running == id) Running = None; Journal.Erase(id); }
    }

    public static class TimeText
    {
        public static string Full(long ms)
        {
            long s = ms / 1000;
            return string.Format(CultureInfo.InvariantCulture, "{0}:{1:00}:{2:00}", s / 3600, s / 60 % 60, s % 60);
        }

        public static string Short(long ms)
        {
            long s = ms / 1000;
            return string.Format(CultureInfo.InvariantCulture, "{0}:{1:00}", s / 3600, s / 60 % 60);
        }

        /// Accepts "2:35", "2:35:10" or "0".
        public static bool TryParse(string text, out long ms)
        {
            ms = 0;
            text = (text ?? "").Trim();
            if (text == "0") return true;
            Match m = Regex.Match(text, @"^([0-9]{1,2}):([0-5]?[0-9])(?::([0-5]?[0-9]))?$");
            if (!m.Success) return false;
            long h = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            long min = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
            long s = m.Groups[3].Success ? int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture) : 0;
            ms = (h * 3600 + min * 60 + s) * 1000;
            return ms <= 24L * 3600 * 1000;
        }

        static readonly string[] Months = { "January", "February", "March", "April", "May", "June",
            "July", "August", "September", "October", "November", "December" };

        /// "January 1", without the year.
        public static string DayMonth(DateTime d) { return string.Format(Lang.T("{1} {0}"), d.Day, Lang.T("of:" + Months[d.Month - 1])); }
        public static string LongDate(DateTime d) { return string.Format(Lang.T("{1} {0}, {2}"), d.Day, Lang.T("of:" + Months[d.Month - 1]), d.Year); }
        public static string MonthYear(DateTime d) { return Lang.T(Months[d.Month - 1]) + " " + d.Year; }
        public static string WeekDay(DateTime d) { return Lang.T(d.DayOfWeek.ToString()); }
    }

    /// The data file: timers (T) and days (D). The previous copy is kept next to it (.bak).
    public static class Store
    {
        const string Header = "# TallyPane v1", End = "# end";

        public static Journal Load(string path, out string notice)
        {
            notice = null;
            bool exists = File.Exists(path);
            Journal j;
            if (exists && TryRead(path, out j)) return j;
            string bak = path + ".bak";
            if (File.Exists(bak) && TryRead(bak, out j))
            {
                if (exists) KeepDamaged(path);
                notice = Lang.T("The data file could not be read, so your time was restored from the backup copy.");
                return j;
            }
            if (exists)
            {
                string kept = KeepDamaged(path);
                notice = Lang.T("The data file is damaged and there is no backup copy. The damaged file was kept as") + "\n" + kept;
            }
            return Journal.Default();
        }

        static string KeepDamaged(string path)
        {
            string to = path + ".damaged-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            File.Move(path, to);
            return to;
        }

        static bool Num(string s, out long v) { return long.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out v); }
        static bool Day(string s, out DateTime d) { return DateTime.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d); }

        static bool TryRead(string path, out Journal j)
        {
            j = null;
            string[] lines = File.ReadAllLines(path, Encoding.UTF8);
            if (lines.Length == 0) return false;
            // The program's name in the first line does not matter, only the layout does.
            if (!Regex.IsMatch(lines[0], @"^# \S+ v[0-9]")) return false;
            Journal r = new Journal();
            bool closed = false;
            for (int i = 1; i < lines.Length; i++)
            {
                if (lines[i].Trim().Length == 0) continue;
                if (lines[i].StartsWith("# ", StringComparison.Ordinal)) { closed = true; continue; }
                string[] p = lines[i].Split('\t');
                if (!ReadLine(r, p)) return false;
            }
            if (!closed) return false;
            j = r;
            return true;
        }

        static bool ReadLine(Journal j, string[] p)
        {
            long id, v;
            if (p[0] == "T")
            {
                long active, order, color;
                if (p.Length != 6 || !Num(p[1], out id) || !Num(p[2], out active) || !Num(p[3], out order) || !Num(p[4], out color)) return false;
                if (id == 0 || id > int.MaxValue || order > int.MaxValue || color >= Journal.MaxActive || p[5].Length == 0 || j.ById((int)id) != null) return false;
                TimerInfo t = new TimerInfo();
                t.Id = (int)id; t.Active = active == 1; t.Order = (int)order; t.Color = (int)color; t.Name = p[5];
                j.Timers.Add(t);
                return true;
            }
            DateTime d;
            if (p[0] != "D" || p.Length < 2 || !Day(p[1], out d)) return false;
            for (int i = 2; i < p.Length; i++)
            {
                string[] kv = p[i].Split('=');
                if (kv.Length != 2 || !Num(kv[0], out id) || !Num(kv[1], out v) || id > int.MaxValue || j.ById((int)id) == null) return false;
                j.Put(d, (int)id, v);
            }
            return true;
        }

        public static void Save(string path, Journal j)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append(Header).Append(" | T: id, active, position, color, name | D: date, id=milliseconds\r\n");
            foreach (TimerInfo t in j.Timers)
                sb.AppendFormat(CultureInfo.InvariantCulture, "T\t{0}\t{1}\t{2}\t{3}\t", t.Id, t.Active ? 1 : 0, t.Order, t.Color).Append(t.Name).Append("\r\n");
            foreach (KeyValuePair<DateTime, Dictionary<int, long>> d in j.Days)
            {
                sb.Append("D\t").Append(d.Key.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                foreach (TimerInfo t in j.Timers)
                {
                    long v;
                    if (d.Value.TryGetValue(t.Id, out v)) sb.AppendFormat(CultureInfo.InvariantCulture, "\t{0}={1}", t.Id, v);
                }
                sb.Append("\r\n");
            }
            sb.Append(End).Append("\r\n");
            WriteSafely(path, new UTF8Encoding(false).GetBytes(sb.ToString()), path + ".bak");
        }

        /// Writes a temporary file first, then swaps it in: a power cut cannot ruin the existing file.
        public static void WriteSafely(string path, byte[] bytes, string backup)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            // If another program has the file open, find out before swapping. Throws IOException.
            if (File.Exists(path)) using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
            string tmp = path + ".tmp";
            try
            {
                using (FileStream f = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    f.Write(bytes, 0, bytes.Length);
                    f.Flush(true);
                }
                if (File.Exists(path)) File.Replace(tmp, path, backup, true);
                else File.Move(tmp, path);
            }
            catch
            {
                try { File.Delete(tmp); } catch (Exception) { }
                throw;
            }
        }
    }
}
