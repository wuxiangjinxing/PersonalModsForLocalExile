using LocalExile.Client.Sdk;
using LocalExile.Client.Sdk.Engine;

namespace LeceCjkFont.Client;

/// <summary>
/// Merges a Simplified Chinese font into LECE's default ImGui overlay font so that
/// the LECE Mod Configuration Menu (and any other overlay text drawn with the default font)
/// can render Chinese characters instead of the '?' fallback glyph.
/// </summary>
public sealed class CjkOverlayFontMod : IClientMod
{
    // Pure TrueType Simplified Chinese font with full CJK coverage, bundled so the
    // overlay font has glyphs even when the game's own CJK font is unavailable.
    private const string BundledFontFileName = "Deng.ttf";

    // Merged glyphs are scaled relative to the host's 13 px default ImGui font.
    // 18 px (~1.38x) keeps CJK comfortable to read in the Mod Configuration Menu.
    private const float OverlayFontSizePixels = 18f;

    // TrueType CJK fallbacks (all must have glyf/loca outlines; no CFF-only OTF).
    private static readonly string[] ExtraDiskFontPaths =
    {
        @"C:/Windows/Fonts/Deng.ttf",
        @"C:/Windows/Fonts/simhei.ttf",
        @"C:/Windows/Fonts/NotoSansSC-VF.ttf",
    };

    private OverlayFontHandle _font;

    public void Load(IClientContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _font = default;

        foreach (string candidate in Candidates(context))
        {
            if (string.IsNullOrWhiteSpace(candidate) || !File.Exists(candidate))
            {
                continue;
            }

            // Load BEFORE any mod that registers standalone overlay fonts (see loadBefore in
            // mod.json): with mergeIntoPrevious=true ImGui merges glyphs into the LAST added
            // ImFont. If autostash registered its 48px Latin font first, our CJK glyphs would
            // merge into that font instead of the default font used by the Mod Configuration
            // Menu, leaving MCM Chinese as '?'. Pre-bake common Simplified Chinese glyphs
            // into the default font so MCM always has them available.
            OverlayFontHandle handle = context.Game.Overlay.LoadFontFromFile(
                candidate,
                sizePixels: OverlayFontSizePixels,
                glyphRange: OverlayFontGlyphRange.ChineseSimplified,
                mergeIntoPrevious: true);
            if (handle.IsValid)
            {
                _font = handle;
                context.Logger.Info($"CJK overlay font merged into LECE default font from '{candidate}'.");
                return;
            }

            context.Logger.Warn($"CJK overlay font rejected for '{candidate}'.");
        }

        context.Logger.Warn("No CJK overlay font found; LECE overlay Chinese text may render as '?'.");
    }

    private static IEnumerable<string> Candidates(IClientContext context)
    {
        yield return Path.Combine(context.ModDirectory, BundledFontFileName);
        foreach (string path in ExtraDiskFontPaths)
        {
            yield return path;
        }
    }

    public void Unload()
    {
        // The scoped overlay service destroys fonts registered by this mod on unload.
        _font = default;
    }
}
