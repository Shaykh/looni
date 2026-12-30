namespace Pnmt.Organization.Application;

/// <summary>Représentation d'une ressource et version de sa ligne (ETag).</summary>
public sealed record Versioned<T>(T Value, uint Version);
