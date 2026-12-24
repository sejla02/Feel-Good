namespace FeelGood.Domain;

public sealed class MemberNotice
{
    public int Id { get; set; }
    public required string OwnerId { get; init; }
    public required string Title { get; init; }
    public required string Body { get; init; }
    public DateTime At { get; init; }
    public DateTime? ReadAt { get; set; }
}
