using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace ClaudeCAD.Plugin.UI
{
    /// <summary>Khung chat – bảng tình trạng các tờ (Core/ShopBoard.cs). Chỉ giữ một bảng: mở lại thì bảng cũ được thay bằng bảng mới ở cuối.</summary>
    public partial class ChatControl
    {
        public event Action ShopBoardRequested;
        private Border _boardCard;
        private MarkdownView _boardText;
        public string BoardForTest => _boardCard?.Parent == null ? null : _boardText.Markdown;

        public void ShowShopBoard(string markdown) => Ui(() =>
        {
            if (_boardCard?.Parent is Panel old) old.Children.Remove(_boardCard);
            var stack = new StackPanel();
            stack.Children.Add(IconLine("📋", Theme.Accent, "Tình trạng các tờ", bold: true));
            _boardText = new MarkdownView { Markdown = markdown, Margin = new Thickness(0, 4, 0, 0) };
            stack.Children.Add(_boardText);
            var row = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            var again = SmallButton("Làm mới", "Đọc lại danh sách, gồm phần máy khác vừa ghi");
            var close = SmallButton("Đóng", "Ẩn bảng này");
            row.Children.Add(again);
            row.Children.Add(close);
            stack.Children.Add(row);
            var card = _boardCard = NoticeCard(stack, "shop-board");
            again.Click += (s, e) => ShopBoardRequested?.Invoke();
            close.Click += (s, e) => { if (card.Parent is Panel p) p.Children.Remove(card); };
            AppendMessage(card);
            ScrollToEnd();
        });
    }
}
