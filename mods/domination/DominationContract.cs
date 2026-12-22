/// <summary>Shared LECE wire contracts compiled into both the Gateway script mod and domination.Client.dll.</summary>
public sealed record ChampionRequest;
public sealed record ChampionToggleRequest;

/// <summary>Server -&gt; client champion snapshot. <see cref="Lines"/> carries grouped, display-ready lines.</summary>
public sealed record ChampionReport(string Name, int Level, string Rarity, string[] Lines, bool CaptureEnabled = true);
