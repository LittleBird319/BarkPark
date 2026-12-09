// Bark Park - small pictures for the list, fetched in the background and kept for a while.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Net;
using System.Threading;
using System.Threading.Tasks;

namespace BarkPark
{
    static class Pictures
    {
        const int Keep = 150;                 // pictures held at once
        const int MaxSide = 480;              // bigger ones are shrunk when they arrive
        static readonly Dictionary<string, Image> _have = new Dictionary<string, Image>();
        static readonly List<string> _order = new List<string>();
        static readonly HashSet<string> _asked = new HashSet<string>();
        static readonly SemaphoreSlim _gate = new SemaphoreSlim(4);
        static SynchronizationContext _ui;

        /// <summary>Raised on the window's thread when a picture has arrived.</summary>
        public static event Action Arrived;

        public static void Start() { _ui = SynchronizationContext.Current; }

        /// <summary>The picture if it is here already; otherwise null, and it is fetched.</summary>
        public static Image Get(string url)
        {
            Image img;
            if (_have.TryGetValue(url, out img)) return img;
            if (_asked.Add(url)) Fetch(url);
            return null;
        }

        static async void Fetch(string url)
        {
            Image made = null;
            await _gate.WaitAsync();
            try
            {
                using (var web = new WebClient())
                {
                    web.Headers[HttpRequestHeader.UserAgent] = "BarkPark/" + Mastodon.Version;
                    var bytes = await web.DownloadDataTaskAsync(url);
                    using (var stream = new MemoryStream(bytes))
                    using (var original = Image.FromStream(stream))
                        made = Shrink(original);
                }
            }
            catch (Exception) { made = null; }
            finally { _gate.Release(); }
            if (_ui == null) return;
            _ui.Post(_ =>
            {
                if (made == null) _failed.Add(url);
                else
                {
                    _have[url] = made;
                    _order.Add(url);
                    while (_order.Count > Keep)
                    {
                        var old = _order[0];
                        _order.RemoveAt(0);
                        Image gone;
                        if (_have.TryGetValue(old, out gone)) { _have.Remove(old); _asked.Remove(old); gone.Dispose(); }
                    }
                }
                var arrived = Arrived;
                if (arrived != null) arrived();
            }, null);
        }

        static readonly HashSet<string> _failed = new HashSet<string>();

        /// <summary>True once fetching has failed, so the row can say so and stop waiting.</summary>
        public static bool Failed(string url) { return _failed.Contains(url); }

        static Image Shrink(Image original)
        {
            int w = original.Width, h = original.Height;
            double k = Math.Min(1.0, (double)MaxSide / Math.Max(w, h));
            int nw = Math.Max(1, (int)(w * k)), nh = Math.Max(1, (int)(h * k));
            var bmp = new Bitmap(nw, nh);
            using (var g = Graphics.FromImage(bmp))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(original, 0, 0, nw, nh);
            }
            return bmp;
        }
    }
}
