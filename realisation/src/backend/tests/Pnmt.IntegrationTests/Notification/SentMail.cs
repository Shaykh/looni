namespace Pnmt.IntegrationTests.Notification;

/// <summary>Courriel reçu, décodé.</summary>
public sealed record SentMail(string From, string Subject, string Body);
