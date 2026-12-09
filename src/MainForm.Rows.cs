// Bark Park - the rows of the list: a line of words, with the post's pictures underneath so the list scrolls like a feed.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace BarkPark
{
    partial class MainForm
    {
        const int MostPictures = 3;

        bool InlinePictures { get { return !_settings.NoPictures && !_settings.NoInlinePictures; } }

        int PictureHeight { get { return (int)(200 * Look.Scale); } }

        /// <summary>The pictures to show under a row. Never before you've chosen to look: not behind a content warning or a sensitive mark.</summary>
        List<Media> RowPictures(Item item)
        {
            var none = new List<Media>();
            if (!InlinePictures || item == null) return none;
            var post = item.Post;
            if (post == null || post.Attachments == null || post.Sensitive || !string.IsNullOrWhiteSpace(post.SpoilerText)) return none;
            return post.Attachments.Where(m => m.PreviewUrl != null && m.PreviewUrl.StartsWith("https://")).Take(MostPictures).ToList();
        }

        const TextFormatFlags WordsFlags = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter | TextFormatFlags.Left;

        void MeasureRow(object sender, MeasureItemEventArgs e)
        {
            var item = e.Index >= 0 && e.Index < _list.Items.Count ? _list.Items[e.Index] as Item : null;
            int words = _list.Font.Height + 8;
            e.ItemHeight = RowPictures(item).Count > 0 ? words + PictureHeight + 8 : words;
        }

        void DrawRow(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= _list.Items.Count) return;
            var item = _list.Items[e.Index] as Item;
            e.DrawBackground();
            var g = e.Graphics;
            int words = e.Font.Height + 8;
            var line = new Rectangle(e.Bounds.Left + 4, e.Bounds.Top, e.Bounds.Width - 8, words);
            TextRenderer.DrawText(g, item == null ? _list.Items[e.Index].ToString() : item.ToString(), e.Font, line, e.ForeColor, WordsFlags);

            var pictures = RowPictures(item);
            int x = e.Bounds.Left + 12, top = e.Bounds.Top + words, h = PictureHeight;
            foreach (var m in pictures)
            {
                if (x >= e.Bounds.Right - 20) break;
                var img = Pictures.Get(m.PreviewUrl);
                Rectangle where;
                if (img == null)
                {
                    where = new Rectangle(x, top, Math.Min(h * 4 / 3, e.Bounds.Right - x - 8), h);
                    using (var pen = new Pen(e.ForeColor)) g.DrawRectangle(pen, where.X, where.Y, where.Width - 1, where.Height - 1);
                    TextRenderer.DrawText(g, Pictures.Failed(m.PreviewUrl) ? S.PictureMissing : S.PictureLoading, e.Font, where, e.ForeColor,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                }
                else
                {
                    int w = Math.Max(1, img.Width * h / Math.Max(1, img.Height));
                    int shown = Math.Min(w, e.Bounds.Right - x - 8);
                    where = new Rectangle(x, top, shown, h);
                    var old = g.InterpolationMode;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    // If the row is too narrow for the whole picture, show the left part of it.
                    g.DrawImage(img, where, new Rectangle(0, 0, img.Width * shown / w, img.Height), GraphicsUnit.Pixel);
                    g.InterpolationMode = old;
                    if (m.Type == "video" || m.Type == "gifv") DrawPlay(g, where);
                }
                x = where.Right + 8;
            }
            e.DrawFocusRectangle();
        }

        /// <summary>A white triangle in a dark circle, so a video's first picture looks like something to play.</summary>
        static void DrawPlay(Graphics g, Rectangle on)
        {
            int d = Math.Min(48, Math.Min(on.Width, on.Height) / 2);
            if (d < 16) return;
            int cx = on.Left + on.Width / 2, cy = on.Top + on.Height / 2;
            var old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var dark = new SolidBrush(Color.FromArgb(170, 0, 0, 0)))
            using (var white = new SolidBrush(Color.White))
            {
                g.FillEllipse(dark, cx - d / 2, cy - d / 2, d, d);
                g.FillPolygon(white, new[] { new Point(cx - d / 6, cy - d / 4), new Point(cx - d / 6, cy + d / 4), new Point(cx + d / 4, cy) });
            }
            g.SmoothingMode = old;
        }
    }
}
