/// <summary>Shared LECE wire contracts compiled into both the Gateway script mod and remote-stash.Client.dll
/// over HostRuleset 0xA0 (NMOD envelope, channel "remote-stash").</summary>
public sealed record OpenStashRequest;
public sealed record CloseStashRequest;
public sealed record ToggleStashRequest;

/// <summary>Client -&gt; server notifications of the real stock stash panel state. The stock client can open or
/// close the panel on its own (Escape, walking out of range, clicking the physical stash), so the server
/// tracks the client's reported state instead of guessing from its own sent packets.</summary>
public sealed record StashOpenedReport;
public sealed record StashClosedReport;
