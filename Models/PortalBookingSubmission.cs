namespace MiniBooking.Models;

// Prospective additive correlation only; no customer/contact/receipt/key plaintext.
// Persisted together with the existing Requested appointment and its Book audit.
// Keep the uniqueness tombstone; bounded lookup expiry is NOT deletion or right to submit again.
public sealed class PortalBookingSubmission
{
    public Guid OrgId { get; set; }
    public string NonceSha256 { get; set; } = "";
    public string ProofSha256 { get; set; } = "";
    public byte[] KeyDigest { get; set; } = Array.Empty<byte>();
    public byte[] IntentDigest { get; set; } = Array.Empty<byte>();
    public string AppointmentCode { get; set; } = "";
    public DateTime RequestedAt { get; set; }
    public DateTimeOffset RecordedAtUtc { get; set; }
    public DateTimeOffset ReconcileUntilUtc { get; set; }
}
