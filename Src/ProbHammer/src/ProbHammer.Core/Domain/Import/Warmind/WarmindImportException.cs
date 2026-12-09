namespace ProbHammer.Core.Domain.Import.Warmind;

/// <summary>A Warmind share link or code could not be turned into a roster; the message is shown to the player.</summary>
public sealed class WarmindImportException(string message) : Exception(message);
