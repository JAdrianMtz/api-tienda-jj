namespace Core.Entities;

public class Error
{
    public Guid Id { get; set; }
    public required string ExceptionType { get; set; }
    public string? RequestPath { get; set; }
    public string? TraceId { get; set; }
    public DateTime OccurredAtUtc { get; set; }
}
