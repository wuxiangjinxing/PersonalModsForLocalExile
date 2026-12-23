/// <summary>Shared LECE wire contracts compiled into both the Gateway script mod and domination.Client.dll.</summary>
/// <remarks>
/// <see cref="ChampionRequest"/> and <see cref="ChampionToggleRequest"/> are client -&gt; server;
/// <see cref="ChampionReport"/> is server -&gt; client. The report carries stable ids plus the server's own
/// English wording as fallback; the client resolves the monster variety, affix and skill <em>names</em> from
/// the localized dat tables (monster/affix/skill), while every description, section and combat/inherited line
/// stays as the server formatted it (the server's Chinese frame is preserved verbatim).
/// </remarks>
public sealed record ChampionRequest;
public sealed record ChampionToggleRequest;

/// <summary>One inherited monster affix. <see cref="ModId"/> is the Mods.dat row id for a localized name;
/// <see cref="EnglishName"/> is the server's fallback name; <see cref="Description"/> is the server-rendered
/// English stat wording (the client does not parse stat_descriptions).</summary>
public sealed record ChampionAffix(string ModId, string EnglishName, string Description);

/// <summary>One usable champion skill. <see cref="ActiveSkillId"/> is the ActiveSkills.dat id for a localized
/// name; <see cref="EnglishName"/> is the server's fallback; <see cref="CooldownSeconds"/> is optional.</summary>
public sealed record ChampionSkill(string ActiveSkillId, string EnglishName, double? CooldownSeconds);

/// <summary>Server -&gt; client champion snapshot. <see cref="TailLines"/> carries the combat and inherited-stat
/// sections as display-ready lines (server Chinese frame, English inherited stat ids).</summary>
public sealed record ChampionReport(
    string VarietyId,
    string VarietyName,
    int Level,
    string Rarity,
    bool CaptureEnabled,
    ChampionAffix[] Affixes,
    ChampionSkill[] Skills,
    string[] TailLines);
