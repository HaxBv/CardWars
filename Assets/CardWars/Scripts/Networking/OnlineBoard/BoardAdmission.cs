using System;
using System.Collections.Generic;
using System.Net;
using System.Security.Cryptography;

namespace CardWars.OnlineBoard
{
    public enum BoardSeat : byte { None, One, Two }

    public readonly struct BoardActor
    {
        public readonly Guid Id;
        public readonly BoardSeat Seat;

        public BoardActor(Guid id, BoardSeat seat) { Id = id; Seat = seat; }
    }

    public interface IBoardAdmissionVerifier
    {
        bool TryVerify(IPAddress peer, bool directLoopbackListener, byte[] proof, out BoardActor actor);
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    // Transient fixture. Proofs are capabilities for local testing, not account credentials.
    public sealed class LoopbackBoardFixture : IBoardAdmissionVerifier
    {
        private readonly Guid[] proofs;
        private readonly Guid[] actors = { Guid.NewGuid(), Guid.NewGuid() };

        public LoopbackBoardFixture(Guid one, Guid two)
        {
            if (one == Guid.Empty || two == Guid.Empty || one == two) throw new ArgumentException("Distinct nonempty fixture proofs required.");
            proofs = new[] { one, two };
        }

        public bool TryVerify(IPAddress peer, bool directLoopbackListener, byte[] proof, out BoardActor actor)
        {
            actor = default;
            if (!directLoopbackListener || !IPAddress.Loopback.Equals(peer) || proof == null || proof.Length != 16) return false;
            for (int i = 0; i < proofs.Length; i++)
            {
                if (!CryptographicOperations.FixedTimeEquals(proof, proofs[i].ToByteArray())) continue;
                actor = new BoardActor(actors[i], (BoardSeat)(i + 1));
                return true;
            }
            return false;
        }
    }
#endif

    public enum BoardAck { Accepted, Duplicate, InvalidActor, Incompatible, Outdated, Closed }

    public sealed class BoardBarrier
    {
        public const uint Compatibility = 1; // Bump when the wire contract or canonical layout changes.
        public Guid MatchId { get; }
        public uint Epoch { get; }
        public bool Closed { get; private set; }
        public int Count => roster.Count;
        public int AckCount => acknowledgements.Count;
        private readonly Dictionary<ulong, BoardActor> roster = new();
        private readonly HashSet<Guid> acknowledgements = new();
        private bool loadedByBoth;
        private bool started;

        public BoardBarrier(Guid matchId, uint epoch) { MatchId = matchId; Epoch = epoch; }

        public bool Bind(ulong connection, BoardActor actor)
        {
            if (Closed || Count >= 2 || actor.Id == Guid.Empty ||
                (actor.Seat != BoardSeat.One && actor.Seat != BoardSeat.Two) || roster.ContainsKey(connection)) return false;
            foreach (var bound in roster.Values)
                if (bound.Id == actor.Id || bound.Seat == actor.Seat) return false;
            roster.Add(connection, actor);
            return true;
        }

        public bool TryGetActor(ulong connection, out BoardActor actor) => roster.TryGetValue(connection, out actor);

        public BoardAck Acknowledge(ulong sender, Guid actorId, Guid matchId, uint epoch, uint compatibility)
        {
            if (Closed || Count != 2) return BoardAck.Closed;
            if (!roster.TryGetValue(sender, out var actor) || actor.Id != actorId) return BoardAck.InvalidActor;
            if (compatibility != Compatibility) return BoardAck.Incompatible;
            if (matchId != MatchId || epoch != Epoch) return BoardAck.Outdated;
            return acknowledgements.Add(actor.Id) ? BoardAck.Accepted : BoardAck.Duplicate;
        }

        public bool ConfirmSceneLoad(IReadOnlyCollection<ulong> completed, IReadOnlyCollection<ulong> timedOut)
        {
            if (Closed || Count != 2 || completed.Count != 2 || timedOut.Count != 0) return false;
            foreach (ulong connection in completed)
                if (!roster.ContainsKey(connection)) return false;
            loadedByBoth = new HashSet<ulong>(completed).Count == Count;
            return loadedByBoth;
        }

        public bool TryStart()
        {
            if (Closed || started || !loadedByBoth || AckCount != 2) return false;
            started = true;
            return true;
        }

        public void Close() { Closed = true; acknowledgements.Clear(); }
    }
}
