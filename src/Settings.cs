// Window position and interface language.
using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace TallyPane
{
    sealed class Settings
    {
        readonly string path;
        public int? X, Y;

        public Settings(string path)
        {
            this.path = path;
            if (!File.Exists(path)) return;
            try
            {
                foreach (string line in File.ReadAllLines(path))
                {
                    string[] p = line.Split('=');
                    if (p.Length != 2) continue;
                    int v;
                    bool number = int.TryParse(p[1], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out v);
                    if (p[0] == "x" && number) X = v;
                    else if (p[0] == "y" && number) Y = v;
                    else if (p[0] == "language" && Array.IndexOf(Lang.Codes, p[1]) >= 0) Lang.Code = p[1];
                }
            }
            catch (IOException) { } catch (UnauthorizedAccessException) { } // defaults are fine
        }

        public void Save()
        {
            StringBuilder s = new StringBuilder();
            if (X.HasValue && Y.HasValue) s.AppendFormat(CultureInfo.InvariantCulture, "x={0}\r\ny={1}\r\n", X, Y);
            s.Append("language=").Append(Lang.Code).Append("\r\n");
            try { Store.WriteSafely(path, new UTF8Encoding(false).GetBytes(s.ToString()), null); }
            catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }
}
