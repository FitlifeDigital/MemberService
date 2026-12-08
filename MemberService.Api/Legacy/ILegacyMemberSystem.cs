namespace MemberService.Api.Legacy;

// Datamodellen fra 2012-medlemssystemet (skjules for resten af løsningen bag adapteren)
public record LegacyMemberRecord(int KundeNr, string BetalingsStatusKode, int BrikAktivFlag);

public interface ILegacyMemberSystem
{
    Task<LegacyMemberRecord?> GetMemberAsync(Guid memberId);
}
