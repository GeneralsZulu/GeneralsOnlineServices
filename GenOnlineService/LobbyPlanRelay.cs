/*
**    GeneralsOnline Game Services - Backend Services for Command & Conquer Generals Online: Zero Hour
**    Copyright (C) 2025  GeneralsOnline Development Team
**
**    This program is free software: you can redistribute it and/or modify
**    it under the terms of the GNU Affero General Public License as
**    published by the Free Software Foundation, either version 3 of the
**    License, or (at your option) any later version.
**
**    This program is distributed in the hope that it will be useful,
**    but WITHOUT ANY WARRANTY; without even the implied warranty of
**    MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
**    GNU Affero General Public License for more details.
**
**    You should have received a copy of the GNU Affero General Public License
**    along with this program.  If not, see <https://www.gnu.org/licenses/>.
*/

namespace GenOnlineService
{
	// Draw Plan: freehand lines teammates draw on the map in the pre game lobby. They get their own
	// message instead of lobby chat, whose 3 messages per 9 s limit is far too slow for live drawing.
	// The payload is opaque to the server; it only checks the size and who may receive it.
	public class WebSocketMessage_LobbyPlanInbound : WebSocketMessage
	{
		public string? data { get; set; }
	}

	public class WebSocketMessage_LobbyPlanOutbound : WebSocketMessage
	{
		public Int64 user_id { get; set; }
		public string? data { get; set; }
	}

	// At most maxMessages inside any windowMilliseconds span.
	public class SlidingWindowRateLimiter
	{
		private readonly Queue<Int64> m_timestamps = new();
		private readonly int m_maxMessages;
		private readonly Int64 m_windowMilliseconds;

		public SlidingWindowRateLimiter(int maxMessages, Int64 windowMilliseconds)
		{
			m_maxMessages = maxMessages;
			m_windowMilliseconds = windowMilliseconds;
		}

		public bool TryConsume(Int64 nowMilliseconds)
		{
			lock (m_timestamps)
			{
				while (m_timestamps.TryPeek(out Int64 timestamp) && nowMilliseconds - timestamp >= m_windowMilliseconds)
				{
					m_timestamps.Dequeue();
				}

				if (m_timestamps.Count >= m_maxMessages)
				{
					return false;
				}

				m_timestamps.Enqueue(nowMilliseconds);
				return true;
			}
		}
	}

	public static class LobbyPlanRelay
	{
		// The client sends at most 4 a second, each under 500 characters.
		public const int MaxPayloadLength = 1024;
		public const int MaxMessagesPerWindow = 20;
		public const Int64 WindowMilliseconds = 2000;
		private const int ObserverSide = -2;

		public static SlidingWindowRateLimiter CreateRateLimiter()
		{
			return new SlidingWindowRateLimiter(MaxMessagesPerWindow, WindowMilliseconds);
		}

		public static bool IsValidPayload(string? data)
		{
			return !string.IsNullOrEmpty(data) && data.Length <= MaxPayloadLength;
		}

		private static bool IsTeamPlayer(LobbyMember member)
		{
			return member.IsHuman() && member.Team >= 0 && member.Side != ObserverSide;
		}

		// The other human players on the sender's team in the sender's lobby. A sender with no team,
		// an observer, or a sender who is not in this lobby shares with nobody.
		public static List<LobbyMember> Recipients(IEnumerable<LobbyMember?> lobbyMembers, Int64 senderUserID)
		{
			List<LobbyMember> result = new();
			LobbyMember? sender = lobbyMembers.FirstOrDefault(m => m != null && m.UserID == senderUserID);
			if (sender == null || !IsTeamPlayer(sender))
			{
				return result;
			}

			foreach (LobbyMember? member in lobbyMembers)
			{
				if (member != null && member.UserID != senderUserID && IsTeamPlayer(member) && member.Team == sender.Team)
				{
					result.Add(member);
				}
			}
			return result;
		}
	}
}
