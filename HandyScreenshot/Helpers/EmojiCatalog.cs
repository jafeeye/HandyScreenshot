using System;
using System.Collections.Generic;
using System.Windows.Media.Imaging;

namespace HandyScreenshot.Helpers
{
    public sealed class EmojiStamp
    {
        public string Name { get; }
        public BitmapSource Image { get; }
        public EmojiStamp(string key, string name)
        {
            Name = name;
            var image = new BitmapImage(new Uri("pack://application:,,,/HandyScreenshot;component/Assets/Emoji/" + key + ".png"));
            image.Freeze();
            Image = image;
        }
    }

    public static class EmojiCatalog
    {
        public static IReadOnlyList<EmojiStamp> Items { get; } = new[]
        {
            new EmojiStamp("1f600", "開心"), new EmojiStamp("1f642", "微笑"), new EmojiStamp("1f602", "笑哭"),
            new EmojiStamp("1f923", "大笑"), new EmojiStamp("1f60d", "愛心眼"), new EmojiStamp("1f60e", "墨鏡"),
            new EmojiStamp("1f914", "思考"), new EmojiStamp("1f605", "流汗笑"), new EmojiStamp("1f62e", "驚訝"),
            new EmojiStamp("1f622", "難過"), new EmojiStamp("1f44d", "讚"), new EmojiStamp("1f44e", "倒讚"),
            new EmojiStamp("1f44f", "拍手"), new EmojiStamp("1f64f", "合掌"), new EmojiStamp("2764", "愛心"),
            new EmojiStamp("1f525", "火焰"), new EmojiStamp("1f389", "慶祝")
        };
    }
}
