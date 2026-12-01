using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ReplayWorkbench.Updater;

/// <summary>
/// Reads the game build number straight out of <c>ffxiv_dx11.exe</c>, so patch day
/// does not have to wait for a recording.
///
/// <para>The client embeds a plain-text revision tag at the start of <c>.data</c>:
/// <c>/*****ff14******rev14363655_2026/11/25_02:18:21****…</c>. The function that
/// fills an FFXIVREPLAY header finds that tag, copies the digits after <c>rev</c> up
/// to the <c>_</c>, parses them base 10 and stores the result at offset 0x10, so
/// this is the very number a recording made on that client carries. Confirmed
/// against every 7.x client from 7.0 (rev10415786) to 7.58h (rev14363655).</para>
/// </summary>
public static class ExeProbe
{
    public const string ExeName = "ffxiv_dx11.exe";

    // Latin-1 maps every byte to one char, so regex offsets are file offsets.
    private static readonly Regex Tag = new(
        @"/\*+ff14\*+rev(\d+)_(\d{4}/\d{2}/\d{2})_(\d{2}:\d{2}:\d{2})",
        RegexOptions.CultureInvariant);

    public sealed record Probe(string Path, int Build, DateTime Stamp);

    /// <summary>
    /// <paramref name="path"/> may be the exe itself, the client's <c>game</c>
    /// folder, or the install root that contains <c>game</c>.
    /// </summary>
    public static Probe Read(string path)
    {
        var exe = Resolve(path);
        var text = Encoding.Latin1.GetString(File.ReadAllBytes(exe));
        var matches = Tag.Matches(text);
        if (matches.Count == 0)
            throw new FatalException(
                $"{exe} has no ff14 revision tag. Is it really the game client? " +
                "(The launcher, boot files and pre-7.0 clients are untested.)");

        var builds = matches.Select(m => m.Groups[1].Value).Distinct().ToList();
        if (builds.Count > 1)
            throw new FatalException($"{exe} carries more than one revision tag ({string.Join(", ", builds)}).");

        var m = matches[0];
        if (!int.TryParse(m.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var build) || build <= 0)
            throw new FatalException($"{exe}: revision tag '{m.Groups[1].Value}' is not a valid build number.");
        DateTime.TryParseExact($"{m.Groups[2].Value} {m.Groups[3].Value}", "yyyy/MM/dd HH:mm:ss",
            CultureInfo.InvariantCulture, DateTimeStyles.None, out var stamp);
        return new Probe(exe, build, stamp);
    }

    private static string Resolve(string path)
    {
        if (File.Exists(path)) return path;
        if (Directory.Exists(path))
        {
            foreach (var candidate in new[] { Path.Combine(path, ExeName), Path.Combine(path, "game", ExeName) })
                if (File.Exists(candidate)) return candidate;
            throw new FatalException($"no {ExeName} in {path} or {Path.Combine(path, "game")}");
        }
        throw new FatalException($"game exe not found: {path}");
    }
}
