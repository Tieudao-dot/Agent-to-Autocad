using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using ClaudeCAD.Plugin.Core;

namespace ClaudeCAD.Plugin.UI
{
    /// <summary>
    /// Bảng duyệt quy tắc (docs/ke-hoach-tim-kiem-bo-quy-tac.md, đợt 2): cửa sổ riêng bên cạnh, không chen vào tin nhắn. Cậu sửa
    /// số, xóa dòng, chọn layer áp dụng, rồi lưu. Hai điều khoản cho số khác nhau hiện cột ⚠ để chọn (xóa dòng không dùng).
    /// </summary>
    public sealed class RuleReviewWindow : Window
    {
        public sealed class Row
        {
            public bool On { get; set; } = true;
            public string Object { get; set; } = "";
            public string Param { get; set; } = "";
            public string Op { get; set; } = ">=";
            public string Value { get; set; } = "";
            public string Value2 { get; set; } = "";
            public string Unit { get; set; } = "m";
            public string Layers { get; set; } = "";
            public string Scope { get; set; } = "";
            public string Kind { get; set; } = "đo được";
            public string Source { get; set; } = "";
            public string Conflict { get; set; } = "";
            public string Text { get; set; } = "";
            public Rule Base;
        }

        public static readonly string[] Ops = { ">=", "<=", "=", "between" };
        public static readonly string[] Units = { "m", "cm", "mm", "m2", "cái" };
        public static readonly string[] Kinds = { "đo được", "ghi chú" };

        private readonly ObservableCollection<Row> _rows = new ObservableCollection<Row>();
        private readonly DataGrid _grid;
        private readonly TextBox _name;
        private readonly TextBlock _error;
        private readonly TextBlock _nameError;
        /// <summary>FB-3: tên → câu báo trùng (null = được); kiểm khi Lưu, trùng thì không lưu, chọn sẵn ô tên để sửa.</summary>
        public Func<string, string> NameCheck;
        private readonly Func<RuleSet, string> _save;
        private readonly IReadOnlyList<string> _layers;
        private readonly Func<string, List<string>> _suggest;
        private readonly RuleSet _set;

        /// <param name="save">lưu bộ quy tắc; trả về null = đã lưu, còn lại là lỗi hiện cho người dùng.</param>
        /// <param name="layers">layer của bản vẽ đang mở (gợi ý).</param>
        /// <param name="suggest">đối tượng → layer gợi ý.</param>
        /// <param name="openSource">bấm nguồn → mở lại file gốc.</param>
        public RuleReviewWindow(RuleSet set, bool isNew, Func<RuleSet, string> save, IReadOnlyList<string> layers, Func<string, List<string>> suggest,
            Action<Rule> openSource, ResourceDictionary theme)
        {
            _set = set; _save = save; _layers = layers ?? new List<string>(); _suggest = suggest;
            Title = "ClaudeCAD — " + (isNew ? "Duyệt bộ quy tắc mới" : "Bộ quy tắc \"" + set.Name + "\"") + string.Concat(RuleGroup.Tags(set).Select(t => " " + t));
            Width = 1100; Height = 560; MinWidth = 600; MinHeight = 300;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ShowInTaskbar = false;
            if (theme != null) Resources.MergedDictionaries.Add(theme);
            Theme.Ref(this, BackgroundProperty, Theme.PanelBg);
            Theme.Ref(this, ForegroundProperty, Theme.Fg);

            var dock = new DockPanel { Margin = new Thickness(10) };
            var top = new StackPanel();
            var nameRow = new DockPanel();
            var nl = new TextBlock { Text = "Tên bộ quy tắc: ", VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(nl, Dock.Left);
            nameRow.Children.Add(nl);
            _name = new TextBox { Text = set.Name ?? "", Name = "RuleSetName", Padding = new Thickness(3) };
            nameRow.Children.Add(_name);
            top.Children.Add(nameRow);
            _nameError = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 2), Visibility = Visibility.Collapsed, FontWeight = FontWeights.SemiBold };
            Theme.Ref(_nameError, TextBlock.ForegroundProperty, Theme.ErrorFg);
            top.Children.Add(_nameError);
            _name.TextChanged += (s, e) => _nameError.Visibility = Visibility.Collapsed;
            top.Children.Add(Muted(isNew
                ? "CAD đề xuất từ các điều khoản cậu tích. Kiểm từng dòng: sửa số, chọn layer áp dụng (cột Layer, cách nhau bằng dấu phẩy), xóa dòng không dùng. " +
                  "Dòng \"đo được\" chưa có layer thì lúc kiểm plugin hỏi cậu đối tượng nằm ở layer / block nào; \"ghi chú\" chỉ nhắc CAD khi vẽ. Chưa lưu thì chưa áp dụng."
                : "Sửa số, chọn layer, bật / tắt từng quy tắc. Lưu để áp dụng cho vẽ và kiểm tra bản vẽ."));
            if (_layers.Count > 0) top.Children.Add(Muted("Layer trong bản vẽ: " + string.Join(", ", _layers.Take(40)) + (_layers.Count > 40 ? " …" : "")));
            if (set.Objects.Count > 0) top.Children.Add(Muted("Đối tượng đã khớp (sửa ở chip 📏 ▸ Khớp đối tượng với layer / block…): " + string.Join("; ", set.Objects.Select(o => o.Object + " → " + o.Describe()))));
            DockPanel.SetDock(top, Dock.Top);
            dock.Children.Add(top);

            var bottom = new DockPanel { Margin = new Thickness(0, 6, 0, 0) };
            var saveBtn = Btn("Lưu", "Lưu bộ quy tắc của dự án");
            saveBtn.IsDefault = true;
            saveBtn.Click += (s, e) => Save();
            var cancel = Btn("Đóng", "Đóng, không lưu thay đổi");
            cancel.Click += (s, e) => Close();
            var del = Btn("Xóa dòng chọn", "Xóa các dòng đang chọn");
            del.Click += (s, e) => { foreach (var r in _grid.SelectedItems.Cast<Row>().ToList()) _rows.Remove(r); };
            var add = Btn("Thêm dòng", "Thêm một quy tắc tự nhập");
            add.Click += (s, e) => _rows.Add(new Row { Base = new Rule { Id = RuleLogic.NewId() } });
            var sug = Btn("Gợi ý layer", "Điền layer cho các dòng chưa có layer, theo tên đối tượng (bỏ dấu, viết tắt, tên layer chuẩn)");
            sug.Click += (s, e) => SuggestAll();
            var src = Btn("Mở nguồn", "Mở lại điều khoản gốc của dòng đang chọn");
            src.Click += (s, e) => { if (_grid.SelectedItem is Row r && r.Base != null) openSource?.Invoke(r.Base); };
            var buttons = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var b in new[] { add, del, sug, src, cancel, saveBtn }) { b.Margin = new Thickness(6, 0, 0, 0); buttons.Children.Add(b); }
            DockPanel.SetDock(buttons, Dock.Right);
            bottom.Children.Add(buttons);
            _error = new TextBlock { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
            Theme.Ref(_error, TextBlock.ForegroundProperty, Theme.ErrorFg);
            bottom.Children.Add(_error);
            DockPanel.SetDock(bottom, Dock.Bottom);
            dock.Children.Add(bottom);

            _grid = new DataGrid
            {
                Name = "RuleGrid", ItemsSource = _rows, AutoGenerateColumns = false, CanUserAddRows = false, CanUserDeleteRows = true,
                HeadersVisibility = DataGridHeadersVisibility.Column, Margin = new Thickness(0, 6, 0, 0), SelectionMode = DataGridSelectionMode.Extended,
            };
            _grid.Columns.Add(new DataGridCheckBoxColumn { Header = "Bật", Binding = new Binding("On") { UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged } });
            _grid.Columns.Add(Text("Đối tượng", "Object", 130));
            _grid.Columns.Add(Text("Thông số", "Param", 110));
            _grid.Columns.Add(Combo("Điều kiện", "Op", Ops, 75));
            _grid.Columns.Add(Text("Giá trị", "Value", 60));
            _grid.Columns.Add(Text("Đến", "Value2", 50));
            _grid.Columns.Add(Combo("Đơn vị", "Unit", Units, 60));
            _grid.Columns.Add(Text("Layer", "Layers", 120));
            _grid.Columns.Add(Text("Phạm vi", "Scope", 110));
            _grid.Columns.Add(Combo("Loại", "Kind", Kinds, 80));
            _grid.Columns.Add(new DataGridTextColumn { Header = "Nguồn", Binding = new Binding("Source"), IsReadOnly = true, Width = 150 });
            // chữ nguồn (câu điều khoản Claude chép lại) được gửi kèm tin cho quy tắc ghi chú: hiện để cậu duyệt được
            _grid.Columns.Add(new DataGridTextColumn
            {
                Header = "Chữ nguồn", Binding = new Binding("Text") { UpdateSourceTrigger = UpdateSourceTrigger.LostFocus }, Width = 220,
                ElementStyle = new Style(typeof(TextBlock)) { Setters = { new Setter(TextBlock.TextWrappingProperty, TextWrapping.Wrap) } },
            });
            _grid.Columns.Add(new DataGridTextColumn { Header = "⚠", Binding = new Binding("Conflict"), IsReadOnly = true, Width = 180 });
            dock.Children.Add(_grid);
            Content = dock;
            new WindowTools(this, _grid, "rules", 1100, 560);   // FB-9: Ctrl + lăn đổi cỡ chữ bảng, nhớ vị trí / kích thước

            foreach (var r in set.Rules) _rows.Add(ToRow(r));
        }

        private static TextBlock Muted(string t)
        {
            var x = new TextBlock { Text = t, TextWrapping = TextWrapping.Wrap, FontSize = 11, Margin = new Thickness(0, 4, 0, 0) };
            Theme.Ref(x, TextBlock.ForegroundProperty, Theme.MutedFg);
            return x;
        }

        private static Button Btn(string text, string tip) => new Button { Content = text, ToolTip = tip, Padding = new Thickness(10, 3, 10, 3) };

        private static DataGridTextColumn Text(string header, string path, double width) =>
            new DataGridTextColumn { Header = header, Binding = new Binding(path) { UpdateSourceTrigger = UpdateSourceTrigger.LostFocus }, Width = width };

        private static DataGridComboBoxColumn Combo(string header, string path, string[] items, double width) =>
            new DataGridComboBoxColumn { Header = header, ItemsSource = items, SelectedItemBinding = new Binding(path), Width = width };

        private static string Num(double? v) => v.HasValue ? v.Value.ToString("0.###", CultureInfo.InvariantCulture).Replace('.', ',') : "";

        public static Row ToRow(Rule r) => new Row
        {
            On = r.Enabled, Object = r.Object, Param = r.Param, Op = r.Op, Value = Num(r.Value), Value2 = Num(r.Value2), Unit = r.Unit,
            Layers = string.Join(", ", r.Layers), Scope = r.Scope, Kind = r.Kind == "note" ? Kinds[1] : Kinds[0], Source = r.Source,
            Conflict = r.Conflict ?? "", Text = r.SourceText, Base = r,
        };

        private static bool TryNum(string s, out double? v)
        {
            v = null;
            s = (s ?? "").Trim().Replace(" ", "");
            if (s.Length == 0) return true;
            if (!double.TryParse(s.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var x) || double.IsNaN(x) || double.IsInfinity(x) || x < 0) return false;
            v = x;
            return true;
        }

        /// <summary>Các dòng → quy tắc đã kiểm; lỗi = câu báo (null = hợp lệ).</summary>
        public static List<Rule> FromRows(IEnumerable<Row> rows, out string error)
        {
            error = null;
            var list = new List<Rule>();
            int i = 0;
            foreach (var row in rows)
            {
                i++;
                if (string.IsNullOrWhiteSpace(row.Object)) { error = $"Dòng {i}: thiếu đối tượng."; return null; }
                if (!TryNum(row.Value, out var v) || !TryNum(row.Value2, out var v2)) { error = $"Dòng {i}: giá trị phải là số (ví dụ 1,4)."; return null; }
                var r = row.Base?.Clone() ?? new Rule { Id = RuleLogic.NewId() };
                r.Enabled = row.On;
                r.Object = RuleLogic.Clean(row.Object);
                r.Param = RuleLogic.Clean(row.Param);
                r.Op = RuleLogic.NormOp(row.Op) ?? ">=";
                r.Value = v; r.Value2 = v2;
                r.Unit = RuleLogic.NormUnit(row.Unit) ?? "m";
                r.Scope = RuleLogic.Clean(row.Scope);
                r.SourceText = RuleLogic.Clean(row.Text);
                r.Kind = row.Kind == Kinds[1] ? "note" : "measure";
                if (r.Kind == "measure" && (!v.HasValue || v <= 0)) { error = $"Dòng {i}: quy tắc \"đo được\" cần giá trị > 0 (hoặc đổi loại thành ghi chú)."; return null; }
                if (r.Op == "between" && !(v2 > v)) { error = $"Dòng {i}: \"between\" cần cột Đến lớn hơn Giá trị."; return null; }
                r.Layers.Clear();
                r.Layers.AddRange((row.Layers ?? "").Split(',', ';').Select(x => x.Trim()).Where(x => x.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).Take(20));
                list.Add(r);
            }
            RuleLogic.MarkConflicts(list);
            return list;
        }

        private void SuggestAll()
        {
            if (_suggest == null) return;
            int n = 0;
            foreach (var r in _rows.Where(x => string.IsNullOrWhiteSpace(x.Layers)))
            {
                var l = _suggest(r.Object);
                if (l.Count > 0) { r.Layers = l[0]; n++; }
            }
            _grid.Items.Refresh();
            _error.Text = n == 0 ? "Không đoán được layer nào; gõ tên layer vào cột Layer." : $"Đã gợi ý layer cho {n} dòng — kiểm lại trước khi lưu.";
        }

        private void Save()
        {
            _grid.CommitEdit(DataGridEditingUnit.Row, true);
            var rules = FromRows(_rows, out var err);
            if (rules == null) { _error.Text = err; return; }
            var set = new RuleSet { Id = _set.Id, Origin = _set.Origin, Name = string.IsNullOrWhiteSpace(_name.Text) ? "Bộ quy tắc" : _name.Text.Trim() };
            var dup = NameCheck?.Invoke(set.Name);
            if (dup != null) { ShowNameError(dup); return; }
            set.Rules.AddRange(rules);
            var why = _save(set);
            if (why != null && why.StartsWith(NameErrorPrefix, StringComparison.Ordinal)) { ShowNameError(why.Substring(NameErrorPrefix.Length)); return; }
            if (why != null) { _error.Text = why; return; }
            Saved = true;
            Close();
        }

        public bool Saved { get; private set; }

        /// <summary>Lỗi lưu bắt đầu bằng chữ này = lỗi về tên: hiện dưới ô tên thay cho dòng lỗi chung.</summary>
        public const string NameErrorPrefix = "name:";

        private void ShowNameError(string message)
        {
            _nameError.Text = "⚠ " + message;
            _nameError.Visibility = Visibility.Visible;
            _name.Focus();
            _name.SelectAll();
        }

        // test
        public int RowCountForTest => _rows.Count;
        public void SetForTest(int row, string layers, string value) { _rows[row].Layers = layers; if (value != null) _rows[row].Value = value; }
        public void SaveForTest() => Save();
        public string ErrorForTest => _error.Text;
        public string NameErrorForTest => _nameError.Visibility == Visibility.Visible ? _nameError.Text : null;
        public void SetNameForTest(string name) => _name.Text = name;
        public bool NameSelectedForTest => _name.SelectionLength == _name.Text.Length && _name.Text.Length > 0;
        public void SuggestForTest() => SuggestAll();
        public string LayersForTest(int row) => _rows[row].Layers;
        public bool HasSourceTextColumnForTest => _grid.Columns.Any(c => (c.Header as string) == "Chữ nguồn");
    }
}
