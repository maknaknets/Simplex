using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Packaging;
using System.Security;
using System.Text;

namespace WpfApp4
{
    /// <summary>Запись .xlsx средствами System.IO.Packaging (WindowsBase) — без Excel и без NuGet.</summary>
    public static class ExcelExport
    {
        class Sheet
        {
            readonly SortedDictionary<int, SortedDictionary<int, string>> rows = new SortedDictionary<int, SortedDictionary<int, string>>();

            public static string Col(int i)
            {
                string s = "";
                i++;
                while (i > 0) { int r = (i - 1) % 26; s = (char)('A' + r) + s; i = (i - 1) / 26; }
                return s;
            }

            void Put(int r, int c, string xml)
            {
                if (!rows.ContainsKey(r)) rows[r] = new SortedDictionary<int, string>();
                rows[r][c] = xml;
            }

            public void Text(int r, int c, string t)
            {
                Put(r, c, "<c r=\"" + Col(c) + (r + 1) + "\" t=\"inlineStr\"><is><t xml:space=\"preserve\">" + SecurityElement.Escape(t) + "</t></is></c>");
            }

            public void Num(int r, int c, double v)
            {
                Put(r, c, "<c r=\"" + Col(c) + (r + 1) + "\"><v>" + v.ToString("R", CultureInfo.InvariantCulture) + "</v></c>");
            }

            public void Formula(int r, int c, string f)
            {
                Put(r, c, "<c r=\"" + Col(c) + (r + 1) + "\"><f>" + SecurityElement.Escape(f) + "</f></c>");
            }

            public string Xml(int firstColWidth)
            {
                StringBuilder sb = new StringBuilder();
                sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
                sb.Append("<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">");
                sb.Append("<cols><col min=\"1\" max=\"1\" width=\"" + firstColWidth + "\" customWidth=\"1\"/></cols><sheetData>");
                foreach (KeyValuePair<int, SortedDictionary<int, string>> row in rows)
                {
                    sb.Append("<row r=\"" + (row.Key + 1) + "\">");
                    foreach (KeyValuePair<int, string> cell in row.Value) sb.Append(cell.Value);
                    sb.Append("</row>");
                }
                sb.Append("</sheetData></worksheet>");
                return sb.ToString();
            }
        }

        public static void Save(string path, bool max, Fraction[] c, Fraction[][] A, Fraction[] b, SimplexResult res)
        {
            int n = c.Length, m = b.Length;

            // ---- Лист 1: задача в виде для «Поиска решения» (как в ЗЛН.xlsx), значения — оптимальный план
            Sheet s1 = new Sheet();
            StringBuilder f = new StringBuilder("F = ");
            for (int j = 0; j < n; j++) f.Append((j > 0 ? " + " : "") + c[j] + "·x" + (j + 1));
            f.Append(max ? " → max" : " → min");
            s1.Text(0, 0, f.ToString());

            int colLeft = n + 1, colSign = n + 2, colB = n + 3, colRest = n + 4;
            s1.Text(2, 0, "Переменные");
            for (int j = 0; j < n; j++) s1.Text(2, 1 + j, "x" + (j + 1));
            s1.Text(2, colLeft, "Левая часть");
            s1.Text(2, colSign, "Знак");
            s1.Text(2, colB, "Ресурс");
            s1.Text(2, colRest, "Остаток");

            s1.Text(3, 0, "Значения");
            for (int j = 0; j < n; j++) s1.Num(3, 1 + j, res.X[j].ToDouble());

            string vars = "$" + Sheet.Col(1) + "$4:$" + Sheet.Col(n) + "$4";
            s1.Text(4, 0, "Целевая функция");
            for (int j = 0; j < n; j++) s1.Num(4, 1 + j, c[j].ToDouble());
            s1.Formula(4, colLeft, "SUMPRODUCT(" + vars + "," + Sheet.Col(1) + "5:" + Sheet.Col(n) + "5)");

            for (int i = 0; i < m; i++)
            {
                int r = 5 + i, rn = r + 1;
                s1.Text(r, 0, "Ограничение " + (i + 1));
                for (int j = 0; j < n; j++) s1.Num(r, 1 + j, A[i][j].ToDouble());
                s1.Formula(r, colLeft, "SUMPRODUCT(" + vars + "," + Sheet.Col(1) + rn + ":" + Sheet.Col(n) + rn + ")");
                s1.Text(r, colSign, "≤");
                s1.Num(r, colB, b[i].ToDouble());
                s1.Formula(r, colRest, Sheet.Col(colB) + rn + "-" + Sheet.Col(colLeft) + rn);
            }

            int note = 5 + m + 1;
            string target = "$" + Sheet.Col(colLeft) + "$5";
            string lhs = "$" + Sheet.Col(colLeft) + "$6:$" + Sheet.Col(colLeft) + "$" + (5 + m);
            string rhs = "$" + Sheet.Col(colB) + "$6:$" + Sheet.Col(colB) + "$" + (5 + m);
            s1.Text(note, 0, "Поиск решения (Данные → Поиск решения):");
            s1.Text(note + 1, 0, "Целевая ячейка: " + target + ", " + (max ? "максимум" : "минимум"));
            s1.Text(note + 2, 0, "Изменяя ячейки: " + vars);
            s1.Text(note + 3, 0, "Ограничения: " + lhs + " <= " + rhs);
            s1.Text(note + 4, 0, "Флажок «Сделать переменные без ограничений неотрицательными»; метод — симплекс-метод (ЛП)");

            StringBuilder ans = new StringBuilder("Ответ: ");
            for (int j = 0; j < n; j++) ans.Append("x" + (j + 1) + " = " + res.X[j] + (j < n - 1 ? ", " : ""));
            ans.Append("; F = " + res.Value);
            s1.Text(note + 6, 0, ans.ToString());

            // ---- Лист 2: симплекс-таблицы по шагам
            Sheet s2 = new Sheet();
            int row = 0;
            foreach (SimplexTable t in res.Tables)
            {
                s2.Text(row++, 0, t.Title);
                foreach (string[] line in t.Rows)
                {
                    for (int k = 0; k < line.Length; k++) s2.Text(row, k, line[k]);
                    row++;
                }
                row++;
            }

            // ---- Упаковка xlsx
            using (Package pkg = Package.Open(path, FileMode.Create))
            {
                const string relBase = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
                Uri wbUri = new Uri("/xl/workbook.xml", UriKind.Relative);
                PackagePart wb = pkg.CreatePart(wbUri, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml");
                pkg.CreateRelationship(wbUri, TargetMode.Internal, relBase + "/officeDocument", "rId1");

                string[] names = { "Задача", "Симплекс-таблицы" };
                Sheet[] sheets = { s1, s2 };
                int[] widths = { 24, 16 };
                StringBuilder wbXml = new StringBuilder();
                wbXml.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
                wbXml.Append("<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"" + relBase + "\"><sheets>");
                for (int k = 0; k < sheets.Length; k++)
                {
                    Uri su = new Uri("/xl/worksheets/sheet" + (k + 1) + ".xml", UriKind.Relative);
                    PackagePart sp = pkg.CreatePart(su, "application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml");
                    WritePart(sp, sheets[k].Xml(widths[k]));
                    wb.CreateRelationship(su, TargetMode.Internal, relBase + "/worksheet", "rId" + (k + 1));
                    wbXml.Append("<sheet name=\"" + SecurityElement.Escape(names[k]) + "\" sheetId=\"" + (k + 1) + "\" r:id=\"rId" + (k + 1) + "\"/>");
                }
                wbXml.Append("</sheets><calcPr fullCalcOnLoad=\"1\"/></workbook>");
                WritePart(wb, wbXml.ToString());
            }
        }

        static void WritePart(PackagePart part, string xml)
        {
            byte[] bytes = new UTF8Encoding(false).GetBytes(xml);
            using (Stream st = part.GetStream(FileMode.Create, FileAccess.Write))
                st.Write(bytes, 0, bytes.Length);
        }
    }
}
