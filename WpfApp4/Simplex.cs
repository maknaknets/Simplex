using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace WpfApp4
{
    /// <summary>Обыкновенная дробь (точная арифметика, чтобы таблицы совпадали с ручным решением).</summary>
    public struct Fraction : IComparable<Fraction>
    {
        public readonly long N;
        public readonly long D;

        public Fraction(long n, long d)
        {
            if (d == 0) throw new DivideByZeroException();
            if (d < 0) { n = -n; d = -d; }
            long g = Gcd(Math.Abs(n), d);
            if (g > 1) { n /= g; d /= g; }
            N = n; D = d;
        }

        public Fraction(long n) : this(n, 1) { }

        static long Gcd(long a, long b)
        {
            while (b != 0) { long t = a % b; a = b; b = t; }
            return a == 0 ? 1 : a;
        }

        public static readonly Fraction Zero = new Fraction(0, 1);
        public static Fraction operator +(Fraction a, Fraction b) { return new Fraction(a.N * b.D + b.N * a.D, a.D * b.D); }
        public static Fraction operator -(Fraction a, Fraction b) { return new Fraction(a.N * b.D - b.N * a.D, a.D * b.D); }
        public static Fraction operator *(Fraction a, Fraction b) { return new Fraction(a.N * b.N, a.D * b.D); }
        public static Fraction operator /(Fraction a, Fraction b) { return new Fraction(a.N * b.D, a.D * b.N); }
        public static Fraction operator -(Fraction a) { return new Fraction(-a.N, a.D); }
        public static bool operator <(Fraction a, Fraction b) { return a.CompareTo(b) < 0; }
        public static bool operator >(Fraction a, Fraction b) { return a.CompareTo(b) > 0; }
        public static bool operator <=(Fraction a, Fraction b) { return a.CompareTo(b) <= 0; }
        public static bool operator >=(Fraction a, Fraction b) { return a.CompareTo(b) >= 0; }
        public double ToDouble() { return (double)N / D; }
        public int CompareTo(Fraction o) { return (N * o.D).CompareTo(o.N * D); }
        public override string ToString() { return D == 1 ? N.ToString() : N + "/" + D; }

        /// <summary>Разбор строки: "5", "2,5", "2.5", "1/3".</summary>
        public static Fraction Parse(string s)
        {
            s = s.Trim().Replace(',', '.');
            if (s.Length == 0) throw new FormatException("Пустое поле.");
            if (s.IndexOf('/') >= 0)
            {
                string[] p = s.Split('/');
                return new Fraction(long.Parse(p[0], CultureInfo.InvariantCulture), long.Parse(p[1], CultureInfo.InvariantCulture));
            }
            decimal v = decimal.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);
            long den = 1;
            while (v != decimal.Truncate(v)) { v *= 10; den *= 10; }
            return new Fraction((long)v, den);
        }
    }

    public class SimplexTable
    {
        public string Title = "";
        public List<string[]> Rows = new List<string[]>();
    }

    public class SimplexResult
    {
        public bool Unbounded;
        public Fraction[] X = new Fraction[0];   // x1..x(n+m), включая балансовые
        public Fraction Value;
        public string Log = "";
        public List<SimplexTable> Tables = new List<SimplexTable>();
    }

    public static class SimplexSolver
    {
        /// <summary>F = c*x -> max/min, A*x <= b, x >= 0, b >= 0. Жордановы исключения, как в методичке.</summary>
        public static SimplexResult Solve(Fraction[] c, Fraction[][] A, Fraction[] b, bool max)
        {
            int n = c.Length, m = b.Length;
            foreach (Fraction v in b)
                if (v < Fraction.Zero) throw new ArgumentException("Свободные члены b должны быть неотрицательными (ограничения вида ≤).");

            Fraction[,] T = new Fraction[m + 1, n + 1];
            for (int i = 0; i < m; i++)
            {
                for (int j = 0; j < n; j++) T[i, j] = A[i][j];
                T[i, n] = b[i];
            }
            for (int j = 0; j < n; j++) T[m, j] = max ? -c[j] : c[j];
            T[m, n] = Fraction.Zero;

            int[] free = new int[n];
            int[] basis = new int[m];
            for (int j = 0; j < n; j++) free[j] = j;
            for (int i = 0; i < m; i++) basis[i] = n + i;

            StringBuilder log = new StringBuilder();
            SimplexResult res = new SimplexResult();

            for (int it = 1; it < 1000; it++)
            {
                int s = 0;
                for (int j = 1; j < n; j++) if (T[m, j] < T[m, s]) s = j;

                string[] ratios = new string[m];
                for (int i = 0; i < m; i++) ratios[i] = "";

                if (T[m, s] >= Fraction.Zero)
                {
                    log.AppendLine(Render(res, T, free, basis, ratios, "Таблица " + it + ". План оптимален (в F-строке нет отрицательных)."));
                    break;
                }

                int r = -1;
                Fraction best = Fraction.Zero;
                for (int i = 0; i < m; i++)
                {
                    if (T[i, s] > Fraction.Zero)
                    {
                        Fraction q = T[i, n] / T[i, s];
                        ratios[i] = q.ToString();
                        if (r < 0 || q < best) { r = i; best = q; }
                    }
                }
                if (r < 0)
                {
                    log.AppendLine(Render(res, T, free, basis, ratios, "Таблица " + it + "."));
                    res.Unbounded = true;
                    break;
                }
                ratios[r] += " min";
                log.AppendLine(Render(res, T, free, basis, ratios,
                    "Таблица " + it + ". Разрешающий столбец x" + (free[s] + 1) + ", строка x" + (basis[r] + 1) + ", элемент " + T[r, s] + "."));

                Fraction p = T[r, s];
                Fraction[,] N = new Fraction[m + 1, n + 1];
                for (int i = 0; i <= m; i++)
                    for (int j = 0; j <= n; j++)
                    {
                        if (i == r && j == s) N[i, j] = new Fraction(1) / p;
                        else if (i == r) N[i, j] = T[r, j] / p;
                        else if (j == s) N[i, j] = -T[i, s] / p;
                        else N[i, j] = T[i, j] - T[i, s] * T[r, j] / p;
                    }
                T = N;
                int tmp = free[s]; free[s] = basis[r]; basis[r] = tmp;
            }

            res.X = new Fraction[n + m];
            for (int k = 0; k < n + m; k++) res.X[k] = Fraction.Zero;
            for (int i = 0; i < m; i++) res.X[basis[i]] = T[i, n];
            res.Value = max ? T[m, n] : -T[m, n];
            res.Log = log.ToString();
            return res;
        }

        static string Render(SimplexResult res, Fraction[,] T, int[] free, int[] basis, string[] ratios, string title)
        {
            int m = basis.Length, n = free.Length;
            List<string[]> rows = new List<string[]>();
            List<string> head = new List<string>();
            head.Add("баз\\своб");
            foreach (int f in free) head.Add("x" + (f + 1));
            head.Add("своб.чл."); head.Add("отношения");
            rows.Add(head.ToArray());
            for (int i = 0; i <= m; i++)
            {
                List<string> row = new List<string>();
                row.Add(i < m ? "x" + (basis[i] + 1) : "F");
                for (int j = 0; j <= n; j++) row.Add(T[i, j].ToString());
                row.Add(i < m ? ratios[i] : "");
                rows.Add(row.ToArray());
            }
            res.Tables.Add(new SimplexTable { Title = title, Rows = rows });
            int[] w = new int[head.Count];
            foreach (string[] r in rows)
                for (int k = 0; k < r.Length; k++) w[k] = Math.Max(w[k], r[k].Length + 2);
            StringBuilder sb = new StringBuilder(title);
            sb.AppendLine();
            foreach (string[] r in rows)
            {
                for (int k = 0; k < r.Length; k++) sb.Append(r[k].PadLeft((w[k] + r[k].Length) / 2).PadRight(w[k]));
                sb.AppendLine();
            }
            return sb.ToString();
        }
    }
}
