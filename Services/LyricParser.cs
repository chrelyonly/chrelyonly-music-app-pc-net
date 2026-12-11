using System.Text.RegularExpressions;
using chrelyonly_music_app_pc_net.Models;

namespace chrelyonly_music_app_pc_net.Services;

public static class LyricParser
{
    private static readonly Regex LyricRegex = new(@"\[(?<min>\d+):(?<sec>\d+)(?:\.(?<ms>\d+))?\](?<text>.*)", RegexOptions.Compiled);

    public static List<LyricLine> Parse(string? rawLyric)
    {
        var result = new List<LyricLine>();
        if (string.IsNullOrWhiteSpace(rawLyric))
        {
            return result;
        }

        var lines = rawLyric.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.RemoveEmptyEntries);
        foreach (var line in lines)
        {
            var match = LyricRegex.Match(line.Trim());
            if (match.Success)
            {
                if (int.TryParse(match.Groups["min"].Value, out int min) &&
                    int.TryParse(match.Groups["sec"].Value, out int sec))
                {
                    int ms = 0;
                    if (match.Groups["ms"].Success)
                    {
                        var msStr = match.Groups["ms"].Value;
                        if (msStr.Length == 2) msStr += "0"; // 24 -> 240ms
                        int.TryParse(msStr, out ms);
                    }

                    var timeSpan = new TimeSpan(0, 0, min, sec, ms);
                    var text = match.Groups["text"].Value.Trim();
                    if (!string.IsNullOrEmpty(text))
                    {
                        result.Add(new LyricLine
                        {
                            TimeSpan = timeSpan,
                            Text = text
                        });
                    }
                }
            }
        }

        return result.OrderBy(l => l.TimeSpan).ToList();
    }
}
