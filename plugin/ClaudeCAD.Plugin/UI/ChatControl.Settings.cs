using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using ClaudeCAD.Plugin.Core;
using ClaudeCAD.Plugin.Drawing;

namespace ClaudeCAD.Plugin.UI
{
    // ChatControl, part: Applying settings and theme: ApplySettings, dark / light, AutoCAD font, Ctrl+wheel zoom, slash templates list.
    public sealed partial class ChatControl
    {
        // ================================================================= settings / theme

        public void ApplySettings(PaletteSettings s) => Ui(() =>
        {
            _settings = s.Clone();
            _suppressSettingsEvents = true;
            try
            {
                _scale.SelectedIndex = Math.Max(0, Array.IndexOf(PaletteSettings.Scales, s.Scale));
                _model.SelectedIndex = Math.Max(0, Array.IndexOf(PaletteSettings.Models, s.Model));
                _effort.SelectedIndex = Math.Max(0, Array.IndexOf(PaletteSettings.Efforts, s.Effort));
                _theme.SelectedIndex = s.Theme == "dark" ? 1 : s.Theme == "light" ? 2 : 0;
                _notify.IsChecked = s.Notify;
                _donePopup.IsChecked = s.DonePopup;
                _visualCheck.IsChecked = s.VisualCheck;
                _planFirst.IsChecked = s.PlanFirst;
                _askCareful.IsChecked = s.AskCareful;
                _suggestCheck.IsChecked = s.Suggestions;
                _hotkey.IsChecked = s.Hotkey;
                _reopen.IsChecked = s.ReopenPalette;
                _versionsCheck.IsChecked = s.Versions;
                _sideSnapshot.IsChecked = s.SnapshotNextToDrawing;
                FontSize = s.FontSize;
                _history = new InputHistoryCursor(s.History);
            }
            finally
            {
                _suppressSettingsEvents = false;
            }
        });

        private void OnSettingsUi()
        {
            if (_suppressSettingsEvents) return;
            _settings.Scale = PaletteSettings.Scales[Math.Max(0, _scale.SelectedIndex)];
            _settings.Model = PaletteSettings.Models[Math.Max(0, _model.SelectedIndex)];
            _settings.Effort = PaletteSettings.Efforts[Math.Max(0, _effort.SelectedIndex)];
            _settings.Theme = _theme.SelectedIndex == 1 ? "dark" : _theme.SelectedIndex == 2 ? "light" : "auto";
            _settings.Notify = _notify.IsChecked == true;
            _settings.DonePopup = _donePopup.IsChecked == true;
            _settings.VisualCheck = _visualCheck.IsChecked == true;
            _settings.PlanFirst = _planFirst.IsChecked == true;
            _settings.AskCareful = _askCareful.IsChecked == true;
            _settings.Suggestions = _suggestCheck.IsChecked == true;
            _settings.Hotkey = _hotkey.IsChecked == true;
            _settings.ReopenPalette = _reopen.IsChecked == true;
            _settings.Versions = _versionsCheck.IsChecked == true;
            _settings.SnapshotNextToDrawing = _sideSnapshot.IsChecked == true;
            if (!_settings.Suggestions) ClearSuggestionsCore();
            SettingsChanged?.Invoke(_settings.Clone());
        }

        public void SetDark(bool dark) => SetDark(dark, null);

        /// <summary>
        /// Repaints the palette. <paramref name="acad"/> carries the colors and font AutoCAD uses for its
        /// own palettes (null = keep the built-in set, e.g. in the UI tests).
        /// </summary>
        public void SetDark(bool dark, AcadTheme.Info acad) => Ui(() =>
        {
            Theme.Apply(Resources, dark, acad);
            ApplyAcadFont(acad);
        });

        /// <summary>
        /// Takes the palette font from AutoCAD. The user's own font size (⚙ ▸ Cỡ chữ) wins, so this only
        /// sets the size while the setting is still on "theo AutoCAD" (FontSize = 0).
        /// </summary>
        private void ApplyAcadFont(AcadTheme.Info acad)
        {
            if (acad == null) return;
            if (acad.Font != null) FontFamily = acad.Font;
            if (acad.FontSize > 0 && (_settings == null || _settings.FontAuto)) FontSize = acad.FontSize;
        }

        private void ChangeFont(int delta)
        {
            // The user picked a size: stop following AutoCAD's palette font size from here on.
            _settings.FontSize = _settings.ClampFont((FontSize > 0 ? FontSize : _settings.FontSize) + delta);
            _settings.FontAuto = false;
            FontSize = _settings.FontSize;
            foreach (var v in _messages.Children.OfType<FrameworkElement>().Select(e => e.Tag).OfType<AssistantView>()) v.Rerender();
            SettingsChanged?.Invoke(_settings.Clone());
        }

        private void OnZoomWheel(object sender, MouseWheelEventArgs e)
        {
            if ((Keyboard.Modifiers & ModifierKeys.Control) == 0) return;
            e.Handled = true;
            ChangeFont(e.Delta > 0 ? 1 : -1);
        }

        public void SetTemplates(List<QuickTemplate> templates) => Ui(() => _templates = templates ?? new List<QuickTemplate>());
    }
}
