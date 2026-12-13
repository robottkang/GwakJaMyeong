using System;

namespace Swordcraft
{
    // Both JsonUtility and the server serialize these fields by name. Seats are 1 and 2.
    [Serializable]
    public class CardDefinition
    {
        public string code, name, cardText;
        public int attack, guardPoint, damage, requiredPosture, finishingPosture;
    }

    [Serializable]
    public class DuelCommand
    {
        public string type; // Posture, Plan, Open, Turn
        public int requestId, posture;
        public int[] cards; // zero-based indices in this request's hand
    }

    [Serializable]
    public class DuelField
    {
        public int hp, posture, deckCount, handCount, discardCount;
        public bool confirmed;
        public string[] plans, discards; // 3 slots, undisclosed codes are empty
        public bool[] invalidated, disabled, protectedCard, cannotTurn;
        public int[] damageBuff, damageDebuff, stabBuff;
        public string[] originals;
        public int[] deployments; // placed 0, opened 1, turned 2, disabled 3
    }

    [Serializable]
    public class DuelSnapshot
    {
        public int seat, turn, slot, first, revision, winner; // slot 0..2, winner 0 while active
        public string phase; // Opening, StrategyPlan, Duel, GameOver
        public string reason;
        public string request; // Posture, Plan, Deploy, or empty when waiting
        public int requestId, postures; // unique per decision, posture bit mask
        public bool canOpen, canTurn;
        public DuelField self, opponent;
        public string[] hand, log;
    }

    [Serializable]
    public class RoomInfo
    {
        public string name;
        public int players;
        public bool playing;
    }

    [Serializable]
    public class ClientMessage
    {
        public string type, room, matchId;
        public bool ready;
        public string[] deck;
        public DuelCommand command;
    }

    [Serializable]
    public class ServerMessage
    {
        public string type, room, matchId, message;
        public RoomInfo[] rooms;
        public int seat, players, seconds;
        public bool ready, opponentReady, disconnected;
        public DuelSnapshot state;
    }
}
