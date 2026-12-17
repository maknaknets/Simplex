using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace WpfApp4
{
    public class ProblemData
    {
        public string Mode = "max";
        public string[] C = new string[0];
        public string[][] A = new string[0][];
        public string[] B = new string[0];
    }

    public partial class MainWindow : Window
    {
        TextBox[] cBoxes = new TextBox[0];
        TextBox[][] aBoxes = new TextBox[0][];
        TextBox[] bBoxes = new TextBox[0];
        const string Filter = "Текстовый файл (*.txt)|*.txt";

        public MainWindow()
        {
            InitializeComponent();
            Build(3, 3, null);
        }

        bool ReadSize(out int n, out int m)
        {
            m = 0;
            if (!int.TryParse(TbN.Text, out n) || !int.TryParse(TbM.Text, out m) || n < 1 || m < 1 || n > 10 || m > 10)
            {
                MessageBox.Show("Количество переменных и ограничений — целые числа от 1 до 10.", "Ошибка");
                return false;
            }
            return true;
        }

        TextBox Box(string text, int row, int col)
        {
            TextBox tb = new TextBox { Width = 60, Margin = new Thickness(2), Text = text, HorizontalContentAlignment = HorizontalAlignment.Center };
            Grid.SetRow(tb, row); Grid.SetColumn(tb, col);
            InputGrid.Children.Add(tb);
            return tb;
        }

        void Label(string text, int row, int col)
        {
            TextBlock tb = new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(4, 0, 4, 0) };
            Grid.SetRow(tb, row); Grid.SetColumn(tb, col);
            InputGrid.Children.Add(tb);
        }

        void Build(int n, int m, ProblemData d)
        {
            InputGrid.Children.Clear();
            InputGrid.RowDefinitions.Clear();
            InputGrid.ColumnDefinitions.Clear();
            for (int j = 0; j < n + 3; j++) InputGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            for (int i = 0; i < m + 2; i++) InputGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            for (int j = 0; j < n; j++) Label("x" + (j + 1), 0, j + 1);
            Label("F =", 1, 0);
            cBoxes = new TextBox[n];
            for (int j = 0; j < n; j++) cBoxes[j] = Box(d != null ? d.C[j] : "", 1, j + 1);

            aBoxes = new TextBox[m][];
            bBoxes = new TextBox[m];
            for (int i = 0; i < m; i++)
            {
                Label("огр. " + (i + 1), i + 2, 0);
                aBoxes[i] = new TextBox[n];
                for (int j = 0; j < n; j++) aBoxes[i][j] = Box(d != null ? d.A[i][j] : "", i + 2, j + 1);
                Label("≤", i + 2, n + 1);
                bBoxes[i] = Box(d != null ? d.B[i] : "", i + 2, n + 2);
            }
        }

        ProblemData ReadData()
        {
            ProblemData d = new ProblemData();
            d.Mode = ((ComboBoxItem)CbMode.SelectedItem).Content.ToString();
            d.C = cBoxes.Select(t => t.Text).ToArray();
            d.A = aBoxes.Select(r => r.Select(t => t.Text).ToArray()).ToArray();
            d.B = bBoxes.Select(t => t.Text).ToArray();
            return d;
        }

        void BtnBuild_Click(object sender, RoutedEventArgs e)
        {
            int n, m;
            if (ReadSize(out n, out m)) { Build(n, m, null); Output.Clear(); }
        }

        bool TrySolve(out ProblemData d, out Fraction[] c, out Fraction[][] A, out Fraction[] b, out SimplexResult res)
        {
            d = null; c = null; A = null; b = null; res = null;
            try
            {
                d = ReadData();
                c = d.C.Select(Fraction.Parse).ToArray();
                A = d.A.Select(r => r.Select(Fraction.Parse).ToArray()).ToArray();
                b = d.B.Select(Fraction.Parse).ToArray();
                res = SimplexSolver.Solve(c, A, b, d.Mode == "max");
                return true;
            }
            catch (Exception ex) when (ex is FormatException || ex is OverflowException || ex is ArgumentException || ex is DivideByZeroException)
            {
                MessageBox.Show(ex is ArgumentException ? ex.Message : "Заполните все поля числами (допустимы 2,5 и 1/3).", "Ошибка");
                return false;
            }
        }

        void BtnSolve_Click(object sender, RoutedEventArgs e)
        {
            ProblemData d; Fraction[] c; Fraction[][] A; Fraction[] b; SimplexResult res;
            if (!TrySolve(out d, out c, out A, out b, out res)) return;

            int n = c.Length, m = b.Length;
            StringBuilder sb = new StringBuilder(res.Log);
            sb.AppendLine();
            if (res.Unbounded)
                sb.AppendLine("Целевая функция неограничена, решения нет.");
            else
            {
                sb.AppendLine("Ответ: " + string.Join(", ", Enumerable.Range(0, n).Select(k => "x" + (k + 1) + " = " + res.X[k])));
                sb.AppendLine("F(" + d.Mode + ") = " + res.Value);
                sb.AppendLine("Остатки ресурсов: " + string.Join(", ", Enumerable.Range(0, m).Select(i => (i + 1) + ": " + res.X[n + i])));
            }
            Output.Text = sb.ToString();
        }

        void BtnExcel_Click(object sender, RoutedEventArgs e)
        {
            ProblemData d; Fraction[] c; Fraction[][] A; Fraction[] b; SimplexResult res;
            if (!TrySolve(out d, out c, out A, out b, out res)) return;
            if (res.Unbounded)
            {
                MessageBox.Show("Целевая функция неограничена, экспортировать нечего.", "Excel");
                return;
            }
            SaveFileDialog dlg = new SaveFileDialog { Filter = "Excel (*.xlsx)|*.xlsx", DefaultExt = ".xlsx" };
            if (dlg.ShowDialog() != true) return;
            try
            {
                ExcelExport.Save(dlg.FileName, d.Mode == "max", c, A, b, res);
                MessageBox.Show("Файл сохранён.", "Excel");
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                MessageBox.Show("Не удалось записать файл (возможно, он открыт в Excel).", "Ошибка");
            }
        }

        void BtnClear_Click(object sender, RoutedEventArgs e)
        {
            foreach (TextBox t in cBoxes.Concat(bBoxes).Concat(aBoxes.SelectMany(r => r))) t.Clear();
            Output.Clear();
        }

        static string Norm(string s)
        {
            return string.IsNullOrWhiteSpace(s) ? "0" : s.Trim().Replace(" ", "");
        }

        static string[] Tokens(string line)
        {
            return line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        }

        // Формат файла: режим; "n m"; строка c; m строк "a1 ... an b"
        void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            SaveFileDialog dlg = new SaveFileDialog { Filter = Filter, DefaultExt = ".txt" };
            if (dlg.ShowDialog() != true) return;
            ProblemData d = ReadData();
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(d.Mode);
            sb.AppendLine(d.C.Length + " " + d.B.Length);
            sb.AppendLine(string.Join(" ", d.C.Select(Norm)));
            for (int i = 0; i < d.B.Length; i++)
                sb.AppendLine(string.Join(" ", d.A[i].Select(Norm)) + " " + Norm(d.B[i]));
            File.WriteAllText(dlg.FileName, sb.ToString(), Encoding.UTF8);
        }

        void BtnLoad_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog dlg = new OpenFileDialog { Filter = Filter };
            if (dlg.ShowDialog() != true) return;
            try
            {
                string[] lines = File.ReadAllLines(dlg.FileName).Where(l => l.Trim().Length > 0).ToArray();
                string[] sz = Tokens(lines[1]);
                int n = int.Parse(sz[0]), m = int.Parse(sz[1]);
                if (n < 1 || m < 1 || n > 10 || m > 10) throw new FormatException();
                ProblemData d = new ProblemData();
                d.Mode = lines[0].Trim() == "min" ? "min" : "max";
                d.C = Tokens(lines[2]);
                if (d.C.Length != n) throw new FormatException();
                d.A = new string[m][];
                d.B = new string[m];
                for (int i = 0; i < m; i++)
                {
                    string[] t = Tokens(lines[3 + i]);
                    if (t.Length != n + 1) throw new FormatException();
                    d.A[i] = t.Take(n).ToArray();
                    d.B[i] = t[n];
                }
                TbN.Text = n.ToString(); TbM.Text = m.ToString();
                CbMode.SelectedIndex = d.Mode == "min" ? 1 : 0;
                Build(n, m, d);
                Output.Clear();
            }
            catch (Exception ex) when (ex is FormatException || ex is IndexOutOfRangeException || ex is IOException)
            {
                MessageBox.Show("Не удалось прочитать файл.", "Ошибка");
            }
        }
    }
}
