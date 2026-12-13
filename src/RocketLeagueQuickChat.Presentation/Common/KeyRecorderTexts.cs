namespace RocketLeagueQuickChat.Presentation.Common;

/// <summary>What a key recorder calls its key, and how it asks for one.</summary>
/// <param name="Name">"Party chat key".</param>
/// <param name="Prompt">Shown in the box while recording, so it has to be short.</param>
/// <param name="SpokenPrompt">What a screen reader says then.</param>
/// <param name="Help">What a screen reader says about the box before that.</param>
public sealed record KeyRecorderTexts(string Name, string Prompt, string SpokenPrompt, string Help);
