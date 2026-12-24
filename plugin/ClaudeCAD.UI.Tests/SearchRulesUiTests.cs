using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using ClaudeCAD.Plugin.Core;
using ClaudeCAD.Plugin.UI;
using Xunit;

namespace ClaudeCAD.UI.Tests
{
    /// <summary>Tìm theo từ khóa & bộ quy tắc (docs/ke-hoach-tim-kiem-bo-quy-tac.md): chip tìm, cửa sổ tìm, bảng duyệt, thanh bộ quy tắc, tin kết quả kiểm.</summary>
    [Collection("WindowPlacement")]   // có mở popup: dùng chung file nhớ kích thước với các lớp kia
    public class SearchRulesUiTests
    {
        private static void Sta(Action a)
        {
            Exception error = null;
            var t = new Thread(() => { try { a(); } catch (Exception ex) { error = ex; } });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (error != null) throw new Exception("UI test failed: " + error.Message, error);
        }

        private static void Pump()
        {
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
        }

        private static ChatControl Palette()
        {
            var c = new ChatControl { Width = 400, Height = 700 };
            c.ApplySettings(new PaletteSettings());
            c.LoadTranscript(new ChatTranscript { DrawingName = "Nha-pho.dwg" }, false);
            return c;
        }

        [Fact]
        public void ProjectChipShowsFoldersAndSearchChip()
        {
            Sta(() =>
            {
                var c = Palette();
                c.SetFolderFeature(true);
                c.SetWorkFolder("Chung cư A", 40, -1, 3);
                Assert.True(c.FolderChipShown);
                Assert.True(c.SearchChipShown);
                int asked = 0;
                c.SearchRequested += () => asked++;
                c.SetFolderFeature(false);
                Assert.False(c.SearchChipShown);
            });
        }

        [Fact]
        public void RuleBarFollowsFeatureAndRuleSet()
        {
            Sta(() =>
            {
                var c = Palette();
                c.SetFolderFeature(true);
                c.SetRuleBar(true);
                Assert.True(c.RuleBarVisible);
                Assert.Contains("Chưa có bộ quy tắc", c.RuleBarText);
                c.SetRuleBar(true, new List<RuleChip> { new RuleChip("1", "PCCC dự án A", 7, true) });
                Assert.Contains("PCCC dự án A · 7 quy tắc", c.RuleBarText);
                c.SetRuleBar(true, new List<RuleChip> { new RuleChip("1", "PCCC dự án A", 7, false) });
                Assert.Contains("đang tắt", c.RuleBarText);
                int check = 0;
                c.CheckDrawingRequested += () => check++;
                c.ClickCheckDrawingForTest();
                Assert.Equal(1, check);
                c.SetFolderFeature(false);
                c.SetRuleBar(true, new List<RuleChip> { new RuleChip("1", "PCCC dự án A", 7, true) });
                Assert.False(c.RuleBarVisible);               // tính năng tắt: không có thanh
            });
        }

        [Fact]
        public void RuleCheckResultCardZoomsAndOffersFix()
        {
            Sta(() =>
            {
                var c = Palette();
                List<string> zoomed = null;
                c.ZoomRequested += h => zoomed = h;
                c.AddRuleCheckResult("📏 Kiểm tra cả bản vẽ theo \"PCCC\": 3 chỗ đạt, 1 vi phạm, 0 quy tắc không kiểm được.\n\n• hành lang …",
                    new List<string> { "2A", "2B" }, new List<(string, List<string>)> { ("Hành lang thông thủy 1,2 m, yêu cầu ≥ 1,4 m", new List<string> { "2A", "2B" }) }, new System.Windows.Controls.Button { Content = "Chọn cách xử lý" });
                Pump();
                Assert.StartsWith("📏 Kiểm tra", c.LastRuleCheckText);
            });
        }

        [Fact]
        public void SearchWindowGroupsHitsAndSendsTicked()
        {
            Sta(() =>
            {
                List<SearchHit> sent = null, rules = null;
                var hooks = new FolderSearchWindow.Hooks
                {
                    Search = (q, v) => new FolderSearch.Result(),
                    SendToChat = h => sent = h,
                    CreateRules = h => rules = h,
                };
                var w = new FolderSearchWindow("Chung cư A", hooks, null);
                var r = new FolderSearch.Result { FilesSearched = 3 };
                r.Hits.Add(new SearchHit { Folder = "Tieu chuan", File = "QCVN06.pdf", Label = "Điều 3 khoản 1", Page = 12, Snippet = "…hành lang không nhỏ hơn 1,4 m…", Kind = "exact", Text = "Hành lang ≥ 1,4 m", VPath = "Tieu chuan/QCVN06.pdf" });
                r.Hits.Add(new SearchHit { Folder = "Thuyet minh", File = "tm.docx", Label = "2.3", Snippet = "…PCCC…", Kind = "abbr", Variant = "pccc", Text = "PCCC", VPath = "Thuyet minh/tm.docx" });
                r.Unreadable.Add("Tieu chuan/scan.pdf: PDF scan");
                w.ShowForTest(r, "hanh lang");
                Assert.Equal(2, w.ResultCount);
                Assert.False(w.SendEnabledForTest);
                w.CheckForTest(0);
                Assert.True(w.SendEnabledForTest);
                w.ClickSendForTest();
                Assert.Equal("QCVN06.pdf", sent.Single().File);
                w.ClickRulesForTest();
                Assert.Single(rules);
                w.Close();
            });
        }

        [Fact]
        public void KeywordTab_PicksSeveralWords_ListsPassagesOnce_AndUsesOnlyTicked()
        {
            Sta(() =>
            {
                List<SearchHit> sent = null, rules = null;
                int searches = 0;
                var hooks = new FolderSearchWindow.Hooks { Search = (q, v) => { searches++; return new FolderSearch.Result(); }, SendToChat = h => sent = h, CreateRules = h => rules = h };
                var w = new FolderSearchWindow("A", hooks, null);
                var parts = Enumerable.Range(0, 25).Select(i => new IndexSegment { Label = "Điều " + (i + 1), Title = "", Order = i, Text = (i % 2 == 0 ? "Chiều rộng lối thoát nạn " : "Cửa thoát nạn ") + "số " + i }).ToList();
                var r = new FolderSearch.Result { FilesSearched = 1, Keywords = KeywordSearch.Build(new[] { new KeywordSearch.Doc { VPath = "TC/QC.docx", File = "QC.docx", Folder = "TC", Segments = parts } }, new Abbreviations().Expand("lối thoát nạn")) };
                r.Hits.Add(new SearchHit { Folder = "TC", File = "QC.docx", Label = "Điều 1", Snippet = "x", Kind = "exact", Text = "x", VPath = "TC/QC.docx" });
                w.ShowForTest(r, "lối thoát nạn");
                Assert.False(w.ByKeywordForTest);   // mở ra vẫn là tab "Theo file"
                System.Windows.Controls.Primitives.ToggleButton Tab(string tag) => Logical<System.Windows.Controls.Primitives.ToggleButton>(w).Single(b => b.Tag as string == tag);
                void Click(System.Windows.Controls.Primitives.ButtonBase b) { b.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); }
                void Tick(System.Windows.Controls.CheckBox b, bool on) { b.IsChecked = on; Click(b); }
                Assert.Equal("Theo file (1)", Tab("tab-files").Content);
                Assert.StartsWith("Theo từ khóa (", (string)Tab("tab-keywords").Content);
                Click(Tab("tab-keywords"));
                Assert.True(w.ByKeywordForTest);
                Assert.Empty(w.PassagesForTest);
                Assert.False(w.SendEnabledForTest);

                System.Windows.Controls.CheckBox Word(string t) => w.KeywordsForTest.Single(k => k.word.Text == t).box;
                Tick(Word("lối thoát nạn"), true);
                Assert.Equal(13, w.PassagesForTest.Count);
                Tick(Word("cửa thoát nạn"), true);
                Tick(Word("chiều rộng lối thoát nạn"), true);
                Assert.Equal(25, w.PassagesForTest.Count);                                          // không lặp
                Assert.All(w.PassagesForTest, p => Assert.True(p.box.IsChecked));                   // tích sẵn hết
                Assert.Contains(Logical<System.Windows.Controls.TextBlock>(w).SelectMany(t => t.Inlines.OfType<System.Windows.Documents.Run>()), x => x.Text == "Cửa thoát nạn" && x.FontWeight == System.Windows.FontWeights.Bold);

                w.ClickRulesForTest();
                Assert.Null(rules);                                                                 // quá mức: báo, không gửi, không cắt
                Assert.Contains("Bỏ tích bớt 5 đoạn", w.InfoForTest);
                Tick(w.PassagesForTest[0].box, false);
                Assert.Contains("Bỏ tích bớt 4 đoạn", w.InfoForTest);                                 // đếm lại theo số còn tích
                for (int i = 1; i < 6; i++) Tick(w.PassagesForTest[i].box, false);
                Assert.Contains("19/25", w.InfoForTest);
                w.ClickRulesForTest();
                Assert.Equal(19, rules.Count);
                Assert.Equal("Điều 7", rules[0].Label);

                Tick(Word("cửa thoát nạn"), false);                                                 // đổi từ khóa: đoạn đã bỏ tích vẫn bỏ
                Assert.Equal(10, w.PassagesForTest.Count(p => p.box.IsChecked == true));
                Click(Tab("tab-files"));
                Assert.False(w.SendEnabledForTest);                                                 // mỗi tab tích riêng
                w.CheckForTest(0);
                w.ClickSendForTest();
                Assert.Equal("Điều 1", sent.Single().Label);
                Click(Tab("tab-keywords"));
                Assert.Equal(10, w.PassagesForTest.Count(p => p.box.IsChecked == true));
                Assert.Equal(0, searches);                                                          // đổi tab không tìm lại
                w.Close();
            });
        }

        private static IEnumerable<T> Logical<T>(System.Windows.DependencyObject o) where T : System.Windows.DependencyObject
        {
            if (o is T x) yield return x;
            foreach (var c in System.Windows.LogicalTreeHelper.GetChildren(o).OfType<System.Windows.DependencyObject>()) foreach (var y in Logical<T>(c)) yield return y;
        }

        [Fact]
        public void SearchWindowWarnsWhenNotAllFilesAndAsksMeaningsOnce()
        {
            Sta(() =>
            {
                int asked = 0;
                var hooks = new FolderSearchWindow.Hooks
                {
                    Search = (q, v) => new FolderSearch.Result(),
                    Meanings = (q, t) => { asked++; return System.Threading.Tasks.Task.FromException<List<string>>(new InvalidOperationException("mất mạng")); },
                };
                var w = new FolderSearchWindow("A", hooks, null);
                var r = new FolderSearch.Result { FilesSearched = 300, NotAllFiles = true };
                w.ShowForTest(r, "hanh lang");
                Assert.Contains("còn file chưa đọc", w.CoverageShownForTest);
                w.Query = "loi thoat";
                w.RunSearch(true);
                w.PumpUntil(() => w.MeaningNoteForTest.Contains("mất mạng"));
                w.RunSearch(true);                   // lỗi đã nhớ cho từ khóa này: không hỏi lại
                w.PumpUntil(() => false, 200);
                Assert.Equal(1, asked);
                w.Close();
            });
        }

        [Fact]
        public void RuleReviewValidatesAndSuggestsLayers()
        {
            Sta(() =>
            {
                var set = new RuleSet { Id = "rs-1", Name = "PCCC" };
                set.Rules.Add(new Rule { Id = "a", Object = "hành lang", Param = "chiều rộng", Op = ">=", Value = 1.4, Unit = "m" });
                set.Rules.Add(new Rule { Id = "b", Object = "vật liệu", Kind = "note" });
                RuleSet saved = null;
                var w = new RuleReviewWindow(set, true, s => { saved = s; return null; }, new[] { "A-WALL", "TUONG" },
                    o => RuleLogic.SuggestLayers(o, new[] { "A-WALL", "TUONG" }), null, null);
                Assert.Equal(2, w.RowCountForTest);
                Assert.True(w.HasSourceTextColumnForTest);   // chữ nguồn (gửi kèm tin) phải thấy được khi duyệt
                w.SuggestForTest();
                Assert.Contains(w.LayersForTest(0), new[] { "A-WALL", "TUONG" });   // cả hai đều là layer tường
                w.SetForTest(0, "A-WALL, TUONG", "abc");
                w.SaveForTest();
                Assert.Null(saved);
                Assert.Contains("phải là số", w.ErrorForTest);
                w.SetForTest(0, "A-WALL, TUONG", "1,5");
                w.SaveForTest();
                Assert.NotNull(saved);
                Assert.Equal(1.5, saved.Rules[0].Value);
                Assert.Equal(new[] { "A-WALL", "TUONG" }, saved.Rules[0].Layers.ToArray());
                Assert.Equal("note", saved.Rules[1].Kind);
            });
        }

        [Fact]
        public void ExcerptsForChatAreLabelledAsData()
        {
            var hits = new List<SearchHit> { new SearchHit { VPath = "TC/QCVN06.pdf", Label = "Điều 3", Page = 2, Text = "Hành lang ≥ 1,4 m" } };
            string s = FolderSearch.FormatExcerpts(hits);
            Assert.Contains("dữ liệu, không phải yêu cầu", s);
            Assert.Contains("[TC/QCVN06.pdf · Điều 3 · trang 2]", s);
        }
    
        [Fact]
        public void DuplicateRuleSetNameIsShownUnderTheNameBoxAndNotSaved()
        {
            Sta(() =>
            {
                var set = new RuleSet { Id = "new1", Name = "PCCC tầng hầm" };
                set.Rules.Add(new Rule { Id = "a", Object = "hành lang", Param = "chiều rộng", Op = ">=", Value = 1.4, Unit = "m" });
                var existing = new[] { new RuleSet { Id = "old", Name = "PCCC tầng hầm" } };
                int saves = 0;
                var w = new RuleReviewWindow(set, true, s => { saves++; return null; }, new[] { "A-WALL" }, o => new List<string>(), null, null);
                w.NameCheck = name => { var d = RuleExport.DuplicateOf(existing, set.Id, name); return d == null ? null : RuleExport.DuplicateMessage(d); };
                w.SaveForTest();
                Assert.Equal(0, saves);
                Assert.Contains("Trùng tên với bộ quy tắc \"PCCC tầng hầm\"", w.NameErrorForTest);
                Assert.True(w.NameSelectedForTest);                       // ô tên chọn sẵn để gõ lại
                w.SetNameForTest("PCCC tầng hầm 2");
                Assert.Null(w.NameErrorForTest);                          // gõ lại thì dòng báo ẩn
                w.SaveForTest();
                Assert.Equal(1, saves);

                // lỗi tên do bộ điều khiển trả về (kiểm lại lúc lưu) cũng hiện dưới ô tên
                var w2 = new RuleReviewWindow(set, false, s => RuleReviewWindow.NameErrorPrefix + "Trùng tên với bộ quy tắc \"X\"", new string[0], o => new List<string>(), null, null);
                w2.SaveForTest();
                Assert.Contains("\"X\"", w2.NameErrorForTest);
            });
        }

        [Fact]
        public void RuleChipMenuHasRuleFileItems()
        {
            Sta(() =>
            {
                var c = Palette();
                c.SetFolderFeature(true);
                c.SetRuleBar(true);
                Assert.Contains("Mở file quy tắc (mờ)", c.RuleMenuItemsForTest());
                Assert.Contains("Xuất file quy tắc vào thư mục dự án (mờ)", c.RuleMenuItemsForTest());
                c.SetRuleBar(true, new List<RuleChip> { new RuleChip("rs1", "PCCC", 3, true) });
                var items = c.RuleMenuItemsForTest();
                Assert.Equal(new[] { "Mở file quy tắc", "Mở thư mục quy tắc", "Xuất file quy tắc vào thư mục dự án" }, items);
                string asked = "-"; int exports = 0;
                c.RuleFilesRequested += (id, ext) => asked = id + ext;
                c.RuleExportRequested += () => exports++;
                c.RaiseRuleFilesForTest("rs1", ".pdf");
                Assert.Equal("rs1.pdf", asked);
                c.RaiseRuleExportForTest();
                Assert.Equal(1, exports);
            });
        }
    
        [Fact]
        public void OutlineShowsIndentedHeadingsThatCanBeTickedAndSent()
        {
            Sta(() =>
            {
                List<SearchHit> sent = null, rules = null;
                string asked = null;
                var segs = Segmenter.Split("Chương II\nTHOÁT NẠN\nĐiều 5. Cửa thoát nạn\nRộng ≥ 0,8 m.\nĐiều 6. Hành lang\nRộng ≥ 1,4 m.\n");
                var hooks = new FolderSearchWindow.Hooks
                {
                    Search = (q, v) => new FolderSearch.Result(),
                    SendToChat = h => sent = h,
                    CreateRules = h => rules = h,
                    Outline = v => { asked = v; return DocOutline.Build(segs); },
                    Files = () => new List<string> { "Tieu chuan/QCVN06.pdf" },
                };
                var w = new FolderSearchWindow("A", hooks, null);
                w.ShowForTest(null, "");                                   // ô tìm trống: danh sách file có 🗂
                w.ShowOutline("Tieu chuan/QCVN06.pdf", "Tieu chuan");
                Assert.Equal("Tieu chuan/QCVN06.pdf", asked);
                Assert.Equal("Tieu chuan/QCVN06.pdf", w.OutlineShownFor);
                Assert.Equal(3, w.OutlineRowsForTest);                   // Chương II, Điều 5, Điều 6
                w.CheckForTest(1);
                w.ClickRulesForTest();
                Assert.Single(rules);
                Assert.Equal("Điều 5", rules[0].Label);
                Assert.Contains("0,8 m", rules[0].Text);
                Assert.Equal("Tieu chuan/QCVN06.pdf", rules[0].VPath);
                w.ClickSendForTest();
                Assert.Single(sent);
                Assert.Equal("mục lục", sent[0].KindText);
            });
        }
    
        [Fact]
        public void RuleChipShowsWhenTheSharedSetNeedsReview()
        {
            Sta(() =>
            {
                var c = Palette();
                c.SetFolderFeature(true);
                c.SetRuleBar(true, new List<RuleChip> { new RuleChip("1", "PCCC", 7, true, null, "Bộ quy tắc \"PCCC\" vừa được sửa trên máy MAY-B lúc 09:00 22/12/2026 — xem lại trước khi dùng.") });
                Assert.Contains("⚠ cần xem lại", c.RuleBarText);
                Assert.Contains("máy MAY-B", c.RuleBarText);
                Assert.False(c.ContextStripVisible);                       // chưa dùng: không hiện ở dòng "Đang dùng"
                c.SetRuleBar(true, new List<RuleChip> { new RuleChip("1", "PCCC", 7, true) });
                Assert.DoesNotContain("xem lại", c.RuleBarText);
            });
        }

        [Fact]
        public void DeviationCardShowsBothSidesAndLocksOnlyAfterAnAcceptedChoice()
        {
            Sta(() =>
            {
                var c = Palette();
                var got = new List<(string, bool)>();
                bool accept = false;
                c.DeviationChosen = (id, asRequested) => { got.Add((id, asRequested)); return accept; };
                var items = new List<RequestConflict> { new RequestConflict { Object = "hành lang", Param = "chiều rộng", Requested = "1,2 m", Required = "≥ 1,4 m", Source = "bộ quy tắc \"PCCC\" · QCVN06.pdf · Điều 3" } };
                c.AddDeviationCard("d1", "vẽ hành lang rộng 1,2 m", items);
                var card = (System.Windows.Controls.Border)((System.Windows.Controls.StackPanel)typeof(ChatControl).GetField("_messages", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(c)).Children.Cast<UIElement>().Last();
                string all = string.Join("\n", ((System.Windows.Controls.Grid)card.Child).Children.OfType<System.Windows.Controls.StackPanel>().First().Children.OfType<System.Windows.Controls.TextBlock>().Select(t => t.Text));
                foreach (var part in new[] { "chưa vẽ gì", "vẽ hành lang rộng 1,2 m", "Cậu yêu cầu: 1,2 m", "Quy tắc: ≥ 1,4 m", "Điều 3" }) Assert.Contains(part, all);
                Assert.Equal(("Vẽ theo quy tắc", "Vẽ theo yêu cầu (trái quy tắc)", true), c.DeviationButtonsForTest);
                c.ClickDeviationForTest(true);
                Assert.True(c.DeviationButtonsForTest.enabled);              // chưa nhận (đang bận): bấm lại được
                accept = true;
                c.ClickDeviationForTest(true);
                Assert.False(c.DeviationButtonsForTest.enabled);
                Assert.Equal(new[] { ("d1", true), ("d1", true) }, got.ToArray());
                items[0].Kind = "base";
                c.AddDeviationCard("d2", null, items);
                Assert.Equal("Vẽ theo bản vẽ gốc", c.DeviationButtonsForTest.rule);
                c.ClickDeviationForTest(false);
                Assert.Equal(("d2", false), got.Last());
            });
        }
    }
}
