// Writes TallyPane.xlsx without third-party libraries. Always in English, whatever the interface language.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace TallyPane
{
    public static class ExcelFile
    {
        // Style numbers from StylesXml
        const int Title = 1, Date = 2, Text = 3, Time = 4, TotalText = 5, TotalTime = 6, Number = 7, TotalNumber = 8, Note = 9, OldTitle = 10, TotalTimePlain = 11;

        public static void Save(string path, Journal journal)
        {
            Store.WriteSafely(path, Build(journal), null);
        }

        static string Col(int n) // 1 -> A
        {
            string s = "";
            for (; n > 0; n = (n - 1) / 26) s = (char)('A' + (n - 1) % 26) + s;
            return s;
        }

        static long Sec(Journal j, DateTime day, int id) { return j.Get(day, id) / 1000; }

        static string Width(int column, double width)
        {
            return "<col min=\"" + column + "\" max=\"" + column + "\" width=\"" + width.ToString(CultureInfo.InvariantCulture) + "\" customWidth=\"1\"/>";
        }

        /// Opens a sheet: column widths and the title row. Timers follow the leading columns in the order they were created;
        /// deleted ones keep their place and get a gray title.
        static StringBuilder Open(Journal j, string[] titles, double[] widths, string note)
        {
            int lead = titles.Length, n = j.Timers.Count;
            StringBuilder sb = new StringBuilder(SheetOpen).Append("<cols>");
            for (int i = 0; i < lead; i++) sb.Append(Width(i + 1, widths[i]));
            for (int i = 0; i < n; i++) sb.Append(Width(lead + i + 1, Math.Max(13, j.Timers[i].Name.Length * 1.25 + 3)));
            sb.Append("</cols><sheetData><row r=\"1\">");
            for (int i = 0; i < lead; i++) sb.Append(T(Col(i + 1) + "1", Title, titles[i]));
            for (int i = 0; i < n; i++) sb.Append(T(Col(lead + i + 1) + "1", j.Timers[i].Active ? Title : OldTitle, j.Timers[i].Name));
            if (note != null) sb.Append(T(Col(lead + n + 2) + "1", Note, note));
            return sb.Append("</row>");
        }

        public static byte[] Build(Journal journal)
        {
            List<DateTime> rows = new List<DateTime>();
            foreach (DateTime d in journal.Days.Keys) if (journal.DayTotal(d) > 0) rows.Add(d);

            using (MemoryStream ms = new MemoryStream())
            {
                using (ZipArchive zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
                {
                    Part(zip, "[Content_Types].xml", "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/><Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/><Override PartName=\"/xl/worksheets/sheet2.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/><Override PartName=\"/xl/worksheets/sheet3.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/><Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/></Types>");
                    Part(zip, "_rels/.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
                    Part(zip, "xl/workbook.xml", "<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets><sheet name=\"Daily\" sheetId=\"1\" r:id=\"rId1\"/><sheet name=\"Weekly\" sheetId=\"2\" r:id=\"rId2\"/><sheet name=\"Monthly\" sheetId=\"3\" r:id=\"rId4\"/></sheets><calcPr calcId=\"191029\"/></workbook>");
                    Part(zip, "xl/_rels/workbook.xml.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/><Relationship Id=\"rId2\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet2.xml\"/><Relationship Id=\"rId4\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet3.xml\"/><Relationship Id=\"rId3\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/></Relationships>");
                    Part(zip, "xl/styles.xml", StylesXml);
                    Part(zip, "xl/worksheets/sheet1.xml", Daily(journal, rows));
                    Part(zip, "xl/worksheets/sheet2.xml", Weekly(journal, rows));
                    Part(zip, "xl/worksheets/sheet3.xml", Monthly(journal, rows));
                }
                return ms.ToArray();
            }
        }

        static void Part(ZipArchive zip, string name, string xml)
        {
            using (Stream s = zip.CreateEntry(name, CompressionLevel.Optimal).Open())
            {
                byte[] b = new UTF8Encoding(false).GetBytes("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\n" + xml);
                s.Write(b, 0, b.Length);
            }
        }

        static string Num(double v) { return v.ToString("R", CultureInfo.InvariantCulture); }
        static double Frac(long seconds) { return seconds / 86400.0; }

        static string T(string cell, int style, string text)
        {
            return "<c r=\"" + cell + "\" s=\"" + style + "\" t=\"inlineStr\"><is><t>" + System.Security.SecurityElement.Escape(text) + "</t></is></c>";
        }
        static string N(string cell, int style, double v) { return "<c r=\"" + cell + "\" s=\"" + style + "\"><v>" + Num(v) + "</v></c>"; }
        static string F(string cell, int style, string formula, double v)
        {
            return "<c r=\"" + cell + "\" s=\"" + style + "\"><f>" + System.Security.SecurityElement.Escape(formula) + "</f><v>" + Num(v) + "</v></c>";
        }

        const string SheetOpen = "<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><sheetViews><sheetView workbookViewId=\"0\"><pane ySplit=\"1\" topLeftCell=\"A2\" activePane=\"bottomLeft\" state=\"frozen\"/></sheetView></sheetViews><sheetFormatPr defaultRowHeight=\"15\"/>";

        static string RowTotal(Journal j, int lead, int r)
        {
            return "SUM(" + Col(lead + 1) + r + ":" + Col(lead + Math.Max(1, j.Timers.Count)) + r + ")";
        }

        static string Daily(Journal j, List<DateTime> rows)
        {
            const int lead = 3;
            int n = j.Timers.Count, r = 1;
            StringBuilder sb = Open(j, new string[] { "Date", "Day", "Total" }, new double[] { 13, 13, 13 },
                "This file is rebuilt automatically. Correct times in the widget's calendar. Gray title: deleted timer.");
            foreach (DateTime d in rows)
            {
                r++;
                sb.Append("<row r=\"" + r + "\">").Append(N("A" + r, Date, d.ToOADate())).Append(T("B" + r, Text, d.DayOfWeek.ToString()))
                  .Append(F("C" + r, TotalTimePlain, RowTotal(j, lead, r), Frac(j.DayTotal(d) / 1000)));
                for (int i = 0; i < n; i++)
                {
                    long s = Sec(j, d, j.Timers[i].Id);
                    if (s > 0) sb.Append(N(Col(lead + 1 + i) + r, Time, Frac(s)));
                }
                sb.Append("</row>");
            }
            sb.Append("</sheetData>");
            if (rows.Count > 0) sb.Append("<autoFilter ref=\"A1:" + Col(lead + n) + r + "\"/>");
            return sb.Append("</worksheet>").ToString();
        }

        static DateTime WeekOf(DateTime d) { return d.AddDays(-(((int)d.DayOfWeek + 6) % 7)); } // Monday
        static DateTime MonthOf(DateTime d) { return new DateTime(d.Year, d.Month, 1); }

        static string Weekly(Journal j, List<DateTime> rows)
        {
            StringBuilder sb = Open(j, new string[] { "Week starts", "Week ends", "Days worked", "Total" }, new double[] { 13, 13, 13, 13 }, null);
            return Periods(sb, j, rows, 4, WeekOf,
                delegate(DateTime start, int r) { return N("A" + r, Date, start.ToOADate()) + N("B" + r, Date, start.AddDays(6).ToOADate()); },
                delegate(DateTime start, int r) { return "Daily!$A:$A,\">=\"&$A" + r + ",Daily!$A:$A,\"<=\"&$B" + r + ")"; });
        }

        static string Monthly(Journal j, List<DateTime> rows)
        {
            StringBuilder sb = Open(j, new string[] { "Month", "Days worked", "Total" }, new double[] { 19, 13, 13 }, null);
            return Periods(sb, j, rows, 3, MonthOf,
                delegate(DateTime start, int r) { return T("A" + r, Text, start.ToString("MMMM yyyy", CultureInfo.InvariantCulture)); },
                delegate(DateTime start, int r)
                {
                    DateTime next = start.AddMonths(1);
                    return "Daily!$A:$A,\">=\"&DATE(" + start.Year + "," + start.Month + ",1),Daily!$A:$A,\"<\"&DATE(" + next.Year + "," + next.Month + ",1))";
                });
        }

        /// One row per week or month, built from live formulas over the Daily sheet, and a grand total.
        static string Periods(StringBuilder sb, Journal j, List<DateTime> rows, int lead, Func<DateTime, DateTime> startOf,
            Func<DateTime, int, string> label, Func<DateTime, int, string> when)
        {
            int n = j.Timers.Count, r = 1;
            SortedDictionary<DateTime, long[]> periods = new SortedDictionary<DateTime, long[]>(); // [days, total, timers...]
            long[] all = new long[n + 2];
            foreach (DateTime d in rows)
            {
                long[] v;
                if (!periods.TryGetValue(startOf(d), out v)) periods[startOf(d)] = v = new long[n + 2];
                v[0]++; all[0]++;
                for (int i = 0; i < n; i++)
                {
                    long s = Sec(j, d, j.Timers[i].Id);
                    v[1] += s; all[1] += s; v[2 + i] += s; all[2 + i] += s;
                }
            }
            foreach (KeyValuePair<DateTime, long[]> p in periods)
            {
                r++;
                string range = when(p.Key, r);
                sb.Append("<row r=\"" + r + "\">").Append(label(p.Key, r))
                  .Append(F(Col(lead - 1) + r, Number, "COUNTIFS(" + range, p.Value[0]))
                  .Append(F(Col(lead) + r, TotalTimePlain, RowTotal(j, lead, r), Frac(p.Value[1])));
                for (int i = 0; i < n; i++)
                {
                    string source = Col(4 + i); // timer columns on the Daily sheet start at D
                    sb.Append(F(Col(lead + 1 + i) + r, Time, "SUMIFS(Daily!$" + source + ":$" + source + "," + range, Frac(p.Value[2 + i])));
                }
                sb.Append("</row>");
            }
            if (periods.Count > 0)
            {
                int t = r + 1;
                sb.Append("<row r=\"" + t + "\">").Append(T("A" + t, TotalText, "All time"));
                for (int i = 2; i < lead - 1; i++) sb.Append("<c r=\"" + Col(i) + t + "\" s=\"" + TotalText + "\"/>");
                for (int i = 0; i < n + 2; i++)
                {
                    string c = Col(lead - 1 + i), sum = "SUM(" + c + "2:" + c + r + ")";
                    sb.Append(i == 0 ? F(c + t, TotalNumber, sum, all[0]) : F(c + t, TotalTime, sum, Frac(all[i])));
                }
                sb.Append("</row>");
            }
            return sb.Append("</sheetData></worksheet>").ToString();
        }

        // Number format 14 is the short date of the reader's own system.
        const string StylesXml = "<styleSheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">"
            + "<numFmts count=\"1\"><numFmt numFmtId=\"164\" formatCode=\"[h]:mm:ss\"/></numFmts>"
            + "<fonts count=\"5\"><font><sz val=\"11\"/><name val=\"Calibri\"/></font><font><b/><sz val=\"11\"/><color rgb=\"FFFFFFFF\"/><name val=\"Calibri\"/></font><font><b/><sz val=\"11\"/><name val=\"Calibri\"/></font><font><i/><sz val=\"10\"/><color rgb=\"FF6B7280\"/><name val=\"Calibri\"/></font><font><b/><sz val=\"11\"/><color rgb=\"FF6B7280\"/><name val=\"Calibri\"/></font></fonts>"
            + "<fills count=\"4\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill><fill><patternFill patternType=\"solid\"><fgColor rgb=\"FF2B3350\"/></patternFill></fill><fill><patternFill patternType=\"solid\"><fgColor rgb=\"FFE5E7EB\"/></patternFill></fill></fills>"
            + "<borders count=\"2\"><border/><border><left/><right/><top style=\"thin\"><color rgb=\"FF2B3350\"/></top><bottom/></border></borders>"
            + "<cellStyleXfs count=\"1\"><xf/></cellStyleXfs><cellXfs count=\"12\"><xf xfId=\"0\"/>"
            + "<xf fontId=\"1\" fillId=\"2\" applyFont=\"1\" applyFill=\"1\" applyAlignment=\"1\"><alignment horizontal=\"center\"/></xf>"
            + "<xf numFmtId=\"14\" applyNumberFormat=\"1\" applyAlignment=\"1\"><alignment horizontal=\"center\"/></xf><xf/>"
            + "<xf numFmtId=\"164\" applyNumberFormat=\"1\"/>"
            + "<xf fontId=\"2\" borderId=\"1\" applyFont=\"1\" applyBorder=\"1\"/><xf numFmtId=\"164\" fontId=\"2\" borderId=\"1\" applyNumberFormat=\"1\" applyFont=\"1\" applyBorder=\"1\"/>"
            + "<xf numFmtId=\"1\" applyNumberFormat=\"1\"/><xf numFmtId=\"1\" fontId=\"2\" borderId=\"1\" applyNumberFormat=\"1\" applyFont=\"1\" applyBorder=\"1\"/>"
            + "<xf fontId=\"3\" applyFont=\"1\"/><xf fontId=\"4\" fillId=\"3\" applyFont=\"1\" applyFill=\"1\" applyAlignment=\"1\"><alignment horizontal=\"center\"/></xf><xf numFmtId=\"164\" fontId=\"2\" applyNumberFormat=\"1\" applyFont=\"1\"/></cellXfs><cellStyles count=\"1\"><cellStyle name=\"Normal\" xfId=\"0\" builtinId=\"0\"/></cellStyles></styleSheet>";
    }
}
