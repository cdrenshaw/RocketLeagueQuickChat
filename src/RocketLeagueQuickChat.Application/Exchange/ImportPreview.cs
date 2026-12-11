namespace RocketLeagueQuickChat.Application.Exchange;

/// <summary>An export file as read, and what importing it would do in each mode. Nothing is written yet.</summary>
public sealed record ImportPreview(ExchangeDocument Document, ImportPlan Add, ImportPlan Replace);
