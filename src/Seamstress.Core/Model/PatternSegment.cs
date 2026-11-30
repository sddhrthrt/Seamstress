using System;
using System.Collections.Generic;

namespace Seamstress.Core.Model;

/// <summary>
/// A reusable slice of geometry shared across multiple pattern pieces.
/// </summary>
public sealed class PatternSegment
{
    public string Id { get; set; } = Document.NewId();
    public string Name { get; set; } = "Segment";
    public string PrototypePieceId { get; set; } = string.Empty;
    public HashSet<string> InstanceIds { get; set; } = new(StringComparer.Ordinal);
    public string? Description { get; set; }
        = null;
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

    /// <summary>True when <paramref name="pieceId"/> is the prototype or one of the instances.</summary>
    public bool IncludesPiece(string? pieceId)
        => pieceId != null
        && (PrototypePieceId == pieceId || InstanceIds.Contains(pieceId));

    public PatternSegment Clone() => new()
    {
        Id = Id,
        Name = Name,
        PrototypePieceId = PrototypePieceId,
        InstanceIds = new HashSet<string>(InstanceIds, StringComparer.Ordinal),
        Description = Description,
        CreatedUtc = CreatedUtc,
    };
}
