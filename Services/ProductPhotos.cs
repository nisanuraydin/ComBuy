using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ComBuy.Services
{
    internal sealed class ProductPhotos
    {
        private readonly Dictionary<string, Image> cache = new Dictionary<string, Image>();

        public ProductPhotos(Control owner)
        {
            owner.Disposed += (sender, args) =>
            {
                foreach (var image in cache.Values) image?.Dispose();
                cache.Clear();
            };
        }

        public Image Get(string barcode)
        {
            if (string.IsNullOrWhiteSpace(barcode)) return null;
            if (cache.TryGetValue(barcode, out var result)) return result;
            using (var source = OpenFoodFactsService.ReadPhoto(barcode))
            {
                if (source == null) return cache[barcode] = null;
                double scale = Math.Min(1, 160.0 / Math.Max(source.Width, source.Height));
                var photo = new Bitmap(Math.Max(1, (int)(source.Width * scale)), Math.Max(1, (int)(source.Height * scale)));
                using (var graphics = Graphics.FromImage(photo))
                {
                    graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    graphics.DrawImage(source, 0, 0, photo.Width, photo.Height);
                }
                return cache[barcode] = photo;
            }
        }

        public static DataGridViewImageColumn Column(int width)
        {
            return new DataGridViewImageColumn
            {
                HeaderText = "Görsel", DataPropertyName = "Photo", ReadOnly = true,
                Width = width, AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                ImageLayout = DataGridViewImageCellLayout.Zoom,
                DefaultCellStyle = new DataGridViewCellStyle
                {
                    Padding = new Padding(4), NullValue = null, Alignment = DataGridViewContentAlignment.MiddleCenter
                }
            };
        }
    }
}
