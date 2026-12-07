using System;
using System.Drawing;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace xTaskForge;

/// <summary>
/// Native screen color grabber and Windows ColorDialog picker (integrated from ColorPickerTool).
/// </summary>
public static class ColorPickerProvider
{
    private static bool _isOpen;

    private static readonly string CustomColorsFilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "xTaskForge",
        "custom_colors.json");

    public static (bool Ok, string Message) GrabColor()
    {
        if (_isOpen)
            return (false, "Color Picker is already open.");

        _isOpen = true;
        try
        {
            Color capturedColor;
            using (var selector = new ScreenColorSelectionForm())
            {
                if (selector.ShowDialog() != DialogResult.OK)
                    return (true, "Color grab cancelled.");

                capturedColor = selector.SelectedColor;
            }

            string hex = FormatHex(capturedColor);
            TrySetClipboardText(hex);
            AddCustomColor(capturedColor);

            using var dialog = new ColorDialog
            {
                FullOpen = true,
                AnyColor = true,
                Color = capturedColor,
                CustomColors = LoadCustomColors()
            };

            if (dialog.ShowDialog() == DialogResult.OK)
            {
                Color selected = dialog.Color;
                string newHex = FormatHex(selected);
                TrySetClipboardText(newHex);
                SaveCustomColors(dialog.CustomColors);
                return (true, $"Color picked: {newHex} (copied to clipboard)");
            }

            return (true, $"Color grabbed: {hex} (copied to clipboard)");
        }
        catch (Exception ex)
        {
            return (false, $"Color grab failed: {ex.Message}");
        }
        finally
        {
            _isOpen = false;
        }
    }

    public static (bool Ok, string Message) PickColor()
    {
        if (_isOpen)
            return (false, "Color Picker is already open.");

        _isOpen = true;
        try
        {
            Color initialColor = ParseColorFromClipboard();

            using var dialog = new ColorDialog
            {
                FullOpen = true,
                AnyColor = true,
                Color = initialColor,
                CustomColors = LoadCustomColors()
            };

            if (dialog.ShowDialog() == DialogResult.OK)
            {
                Color selected = dialog.Color;
                string newHex = FormatHex(selected);
                TrySetClipboardText(newHex);
                SaveCustomColors(dialog.CustomColors);
                return (true, $"Color picked: {newHex} (copied to clipboard)");
            }

            return (true, "Color picker closed.");
        }
        catch (Exception ex)
        {
            return (false, $"Color picker failed: {ex.Message}");
        }
        finally
        {
            _isOpen = false;
        }
    }

    public static Color ParseColorFromClipboard()
    {
        try
        {
            if (System.Windows.Forms.Clipboard.ContainsText())
            {
                string text = System.Windows.Forms.Clipboard.GetText().Trim();
                if (!string.IsNullOrEmpty(text))
                {
                    try
                    {
                        return ColorTranslator.FromHtml(text);
                    }
                    catch { }

                    if (!text.StartsWith('#'))
                    {
                        try
                        {
                            return ColorTranslator.FromHtml("#" + text);
                        }
                        catch { }
                    }

                    var nums = Regex.Matches(text, @"\d+");
                    if (nums.Count >= 3 &&
                        int.TryParse(nums[0].Value, out int rRaw) &&
                        int.TryParse(nums[1].Value, out int gRaw) &&
                        int.TryParse(nums[2].Value, out int bRaw))
                    {
                        int r = Math.Clamp(rRaw, 0, 255);
                        int g = Math.Clamp(gRaw, 0, 255);
                        int b = Math.Clamp(bRaw, 0, 255);
                        return Color.FromArgb(r, g, b);
                    }
                }
            }
        }
        catch { }

        return Color.White;
    }

    private static string FormatHex(Color color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";

    private static void TrySetClipboardText(string text)
    {
        try
        {
            System.Windows.Forms.Clipboard.SetText(text);
        }
        catch { }
    }

    private static int[] LoadCustomColors()
    {
        try
        {
            if (File.Exists(CustomColorsFilePath))
            {
                string json = File.ReadAllText(CustomColorsFilePath);
                int[]? colors = JsonSerializer.Deserialize<int[]>(json);
                if (colors != null && colors.Length == 16)
                    return colors;
            }
        }
        catch { }

        int[] defaults = new int[16];
        int whiteOle = ColorTranslator.ToOle(Color.White);
        for (int i = 0; i < 16; i++)
            defaults[i] = whiteOle;
        return defaults;
    }

    private static void SaveCustomColors(int[]? colors)
    {
        try
        {
            if (colors != null && colors.Length == 16)
            {
                string? dir = Path.GetDirectoryName(CustomColorsFilePath);
                if (!string.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);

                File.WriteAllText(CustomColorsFilePath, JsonSerializer.Serialize(colors));
            }
        }
        catch { }
    }

    private static void AddCustomColor(Color newColor)
    {
        int[] colors = LoadCustomColors();
        int newOle = ColorTranslator.ToOle(newColor);

        for (int i = 15; i > 0; i--)
            colors[i] = colors[i - 1];
        colors[0] = newOle;

        SaveCustomColors(colors);
    }

    private sealed class ScreenColorSelectionForm : Form
    {
        private readonly Bitmap _screenSnapshot;
        public Color SelectedColor { get; private set; }

        public ScreenColorSelectionForm()
        {
            // Capture the full virtual screen BEFORE showing the overlay
            Rectangle bounds = SystemInformation.VirtualScreen;
            _screenSnapshot = new Bitmap(bounds.Width, bounds.Height);
            using (Graphics g = Graphics.FromImage(_screenSnapshot))
            {
                g.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size);
            }

            DoubleBuffered = true;
            BackColor = Color.Black;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Bounds = bounds;
            TopMost = true;
            Cursor = Cursors.Cross;
            ShowInTaskbar = false;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // Avoid white flicker
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.DrawImageUnscaled(_screenSnapshot, 0, 0);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right)
            {
                DialogResult = DialogResult.Cancel;
                Close();
                return;
            }

            if (e.X >= 0 && e.X < _screenSnapshot.Width && e.Y >= 0 && e.Y < _screenSnapshot.Height)
            {
                SelectedColor = _screenSnapshot.GetPixel(e.X, e.Y);
                DialogResult = DialogResult.OK;
                Close();
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                SelectedColor = ParseColorFromClipboard();
                DialogResult = DialogResult.OK;
                Close();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _screenSnapshot.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
