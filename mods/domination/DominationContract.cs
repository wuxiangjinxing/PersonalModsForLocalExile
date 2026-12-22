/// <summary>Shared LECE wire contracts compiled into both the Gateway script mod and domination.Client.dll.</summary>
/// <remarks><see cref="ChampionRequest"/> and <see cref="ChampionToggleRequest"/> are client -&gt; server;
/// <see cref="ChampionReport"/> is server -&gt; client.</remarks>
public sealed record ChampionRequest;
public sealed record ChampionToggleRequest;

/// <summary>Server -&gt; client champion snapshot. <see cref="Lines"/> carries grouped, display-ready lines.</summary>
public sealed record ChampionReport(string Name, int Level, string Rarity, string[] Lines, bool CaptureEnabled = true);
