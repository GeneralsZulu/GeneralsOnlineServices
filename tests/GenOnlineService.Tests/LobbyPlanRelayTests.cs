using GenOnlineService;
using Xunit;

namespace GenOnlineService.Tests
{
	public class LobbyPlanRelayTests
	{
		private static LobbyMember Member(Int64 userID, int team, EPlayerType state = EPlayerType.SLOT_PLAYER, int side = 0)
		{
			LobbyMember m = new(null!, null, userID, "p" + userID, "p" + userID, 0, side, 0, -1, state, 0, true);
			m.UpdateTeam(team);
			return m;
		}

		private static List<Int64> Ids(IEnumerable<LobbyMember?> members, Int64 sender)
		{
			return LobbyPlanRelay.Recipients(members, sender).Select(m => m.UserID).OrderBy(id => id).ToList();
		}

		[Fact]
		public void Strokes_go_to_teammates_only()
		{
			LobbyMember?[] lobby = { Member(1, 0), Member(2, 0), Member(3, 1), Member(4, 0), null };
			Assert.Equal(new List<Int64> { 2, 4 }, Ids(lobby, 1));
			Assert.Empty(Ids(lobby, 3)); // alone on team 1
		}

		[Fact]
		public void Strokes_never_leave_the_senders_lobby()
		{
			LobbyMember?[] lobbyA = { Member(1, 0), Member(2, 0) };
			LobbyMember?[] lobbyB = { Member(5, 0), Member(6, 0) };
			Assert.Equal(new List<Int64> { 2 }, Ids(lobbyA, 1));
			// the server looks the sender up in the lobby it relays to; a stranger there reaches nobody
			Assert.Empty(Ids(lobbyB, 1));
		}

		[Fact]
		public void No_team_observers_and_ai_neither_send_nor_receive()
		{
			LobbyMember?[] lobby = { Member(1, -1), Member(2, -1), Member(3, 0), Member(4, 0, side: -2), Member(5, 0, EPlayerType.SLOT_BRUTAL_AI), Member(6, 0) };
			Assert.Empty(Ids(lobby, 1));          // no team shares with nobody, not even other no team players
			Assert.Equal(new List<Int64> { 6 }, Ids(lobby, 3)); // the observer and the AI on team 0 get nothing
			Assert.Empty(Ids(lobby, 4));          // an observer cannot send
		}

		[Fact]
		public void Payload_must_be_present_and_capped()
		{
			Assert.False(LobbyPlanRelay.IsValidPayload(null));
			Assert.False(LobbyPlanRelay.IsValidPayload(""));
			Assert.True(LobbyPlanRelay.IsValidPayload(new string('1', LobbyPlanRelay.MaxPayloadLength)));
			Assert.False(LobbyPlanRelay.IsValidPayload(new string('1', LobbyPlanRelay.MaxPayloadLength + 1)));
		}

		[Fact]
		public void Rate_limit_allows_live_drawing_and_stops_floods()
		{
			SlidingWindowRateLimiter limiter = LobbyPlanRelay.CreateRateLimiter();
			// the client's pace, 4 a second, for 10 seconds: never limited
			Int64 t;
			for (t = 0; t < 10000; t += 250)
			{
				Assert.True(limiter.TryConsume(t));
			}

			// a flood inside one window stops at the cap, then recovers once the window passes
			SlidingWindowRateLimiter flood = LobbyPlanRelay.CreateRateLimiter();
			int i;
			for (i = 0; i < LobbyPlanRelay.MaxMessagesPerWindow; ++i)
			{
				Assert.True(flood.TryConsume(100000));
			}
			Assert.False(flood.TryConsume(100000));
			Assert.False(flood.TryConsume(100000 + LobbyPlanRelay.WindowMilliseconds - 1));
			Assert.True(flood.TryConsume(100000 + LobbyPlanRelay.WindowMilliseconds));
		}
	}
}
