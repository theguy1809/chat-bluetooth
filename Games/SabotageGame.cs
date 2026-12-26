using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace BluetoothChat
{
    /// <summary>Rules and static map data for the hidden-role game Sabotage.</summary>
    public static class SabotageRules
    {
        public const int RoomCount = 9;
        public const int HubRoom = 4;
        public const int MinPlayers = 3;
        public const int MaxPlayers = 6;
        public const int TasksPerPlayer = 3;

        public const long KillCooldownMs = 12000;
        public const long InitialKillCooldownMs = 9000;
        public const long MeetingDurationMs = 45000;
        public const long MeetingCooldownMs = 12000;
        public const long KillResetAfterMeetingMs = 9000;

        // 3x3 station grid: Bridge, Reactor, Medbay / Cargo, Hub, Lab / Engine, Comms, Armory.
        public static readonly string[] RoomKeys =
        {
            "bridge", "reactor", "medbay",
            "cargo", "hub", "lab",
            "engine", "comms", "armory"
        };

        public static readonly int[][] Adjacency =
        {
            new[] { 1, 3 },
            new[] { 0, 2, 4 },
            new[] { 1, 5 },
            new[] { 0, 4, 6 },
            new[] { 1, 3, 5, 7 },
            new[] { 2, 4, 8 },
            new[] { 3, 7 },
            new[] { 4, 6, 8 },
            new[] { 5, 7 }
        };

        public static readonly SabTaskDef[] Tasks =
        {
            new SabTaskDef(0, 1, "wires"),
            new SabTaskDef(1, 6, "fuel"),
            new SabTaskDef(2, 2, "samples"),
            new SabTaskDef(3, 0, "course"),
            new SabTaskDef(4, 7, "comms"),
            new SabTaskDef(5, 3, "crates")
        };

        private static readonly int[,] Distances = BuildDistances();

        private static int[,] BuildDistances()
        {
            var d = new int[RoomCount, RoomCount];
            for (int i = 0; i < RoomCount; i++)
                for (int j = 0; j < RoomCount; j++)
                    d[i, j] = i == j ? 0 : 999;
            for (int i = 0; i < RoomCount; i++)
                foreach (int j in Adjacency[i]) d[i, j] = 1;
            for (int k = 0; k < RoomCount; k++)
                for (int i = 0; i < RoomCount; i++)
                    for (int j = 0; j < RoomCount; j++)
                        if (d[i, k] + d[k, j] < d[i, j]) d[i, j] = d[i, k] + d[k, j];
            return d;
        }

        public static bool IsValidRoom(int room)
        {
            return room >= 0 && room < RoomCount;
        }

        public static bool AreAdjacent(int from, int to)
        {
            if (from == to || !IsValidRoom(from) || !IsValidRoom(to)) return false;
            foreach (int next in Adjacency[from]) if (next == to) return true;
            return false;
        }

        public static int PathLength(int from, int to)
        {
            if (!IsValidRoom(from) || !IsValidRoom(to)) return 999;
            return Distances[from, to];
        }

        /// <summary>One adjacent step from <paramref name="from"/> toward <paramref name="to"/>.</summary>
        public static int NextStepToward(int from, int to)
        {
            if (!IsValidRoom(from) || !IsValidRoom(to) || from == to) return from;
            int best = from;
            int bestDist = Distances[from, to];
            foreach (int next in Adjacency[from])
            {
                if (Distances[next, to] < bestDist)
                {
                    best = next;
                    bestDist = Distances[next, to];
                }
            }
            return best;
        }

        public static int RoomColumn(int room) { return room % 3; }
        public static int RoomRow(int room) { return room / 3; }

        public static SabTaskDef Task(int id)
        {
            if (id < 0 || id >= Tasks.Length) return null;
            return Tasks[id];
        }
    }

    public sealed class SabTaskDef
    {
        public int Id { get; private set; }
        public int Room { get; private set; }
        public string Kind { get; private set; }

        public SabTaskDef(int id, int room, string kind)
        {
            Id = id;
            Room = room;
            Kind = kind;
        }
    }

    public sealed class SabotagePlayer
    {
        public string Id;
        public string PeerId;
        public string Name;
        public int Color;
        public bool IsHost;
        public bool IsBot;
        public bool IsSaboteur;
        public bool Alive = true;
        public bool DeathKnown;
        public bool EmergencyUsed;
        public int Room = SabotageRules.HubRoom;
        public List<int> Tasks = new List<int>();
        public HashSet<int> Done = new HashSet<int>();
        public long KillReadyAtMs;
        public long NextBotActionAtMs;

        public bool HasPendingTaskIn(int room)
        {
            foreach (int id in Tasks)
            {
                if (Done.Contains(id)) continue;
                SabTaskDef def = SabotageRules.Task(id);
                if (def != null && def.Room == room) return true;
            }
            return false;
        }

        public int PendingTaskIn(int room)
        {
            foreach (int id in Tasks)
            {
                if (Done.Contains(id)) continue;
                SabTaskDef def = SabotageRules.Task(id);
                if (def != null && def.Room == room) return id;
            }
            return -1;
        }

        public int NextPendingTask()
        {
            foreach (int id in Tasks)
                if (!Done.Contains(id)) return id;
            return -1;
        }
    }

    public sealed class SabBody
    {
        [JsonProperty("r")] public int Room;
        [JsonProperty("v")] public string VictimId;
        [JsonProperty("n")] public string VictimName;

        /// <summary>Local bookkeeping only: crew who were in the room when the kill happened.</summary>
        [JsonIgnore] public HashSet<string> Witnesses = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    }

    public sealed class SabPlayerView
    {
        [JsonProperty("id")] public string Id;
        [JsonProperty("n")] public string Name;
        [JsonProperty("c")] public int Color;
        [JsonProperty("r")] public int Room;
        [JsonProperty("a")] public bool Alive;
        [JsonProperty("h")] public bool Host;
        [JsonProperty("b")] public bool Bot;
        [JsonProperty("hd")] public bool Hidden;
    }

    public sealed class SabMeetingView
    {
        [JsonProperty("by")] public string CalledById;
        [JsonProperty("bn")] public string CalledByName;
        [JsonProperty("r")] public string Reason;
        [JsonProperty("vn")] public string VictimName;
        [JsonProperty("v")] public string[] VotedBy;
        [JsonProperty("yv")] public string YourVote;
    }

    public sealed class SabEventView
    {
        [JsonProperty("s")] public int Seq;
        [JsonProperty("k")] public string Kind;
        [JsonProperty("a")] public string A;
        [JsonProperty("b")] public string B;
        [JsonProperty("r")] public string Role;
    }

    /// <summary>
    /// State message for Sabotage. Host creates one snapshot per recipient so hidden information
    /// (roles, tasks and unreported deaths) never leaks over the wire.
    /// </summary>
    public sealed class SabotageSnapshot
    {
        private const int MaxJsonLength = 3900;

        private static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
        {
            Formatting = Formatting.None,
            NullValueHandling = NullValueHandling.Ignore,
            MissingMemberHandling = MissingMemberHandling.Ignore
        };

        [JsonProperty("ph")] public string Phase { get; set; } = "lobby";
        [JsonProperty("win")] public string Winner { get; set; } = string.Empty;
        [JsonProperty("rsn")] public string Reason { get; set; } = string.Empty;
        [JsonProperty("you")] public string You { get; set; } = string.Empty;
        [JsonProperty("role")] public string Role { get; set; } = string.Empty;
        [JsonProperty("tk")] public int[] Tasks { get; set; } = new int[0];
        [JsonProperty("dn")] public int[] Done { get; set; } = new int[0];
        [JsonProperty("kl")] public long KillLeftMs { get; set; }
        [JsonProperty("ml")] public long MeetingLeftMs { get; set; }
        [JsonProperty("mc")] public long MeetingCooldownMs { get; set; }
        [JsonProperty("eu")] public bool EmergencyUsed { get; set; }
        [JsonProperty("dt")] public int DoneTotal { get; set; }
        [JsonProperty("tt")] public int TotalTasks { get; set; }
        [JsonProperty("pl")] public SabPlayerView[] Players { get; set; } = new SabPlayerView[0];
        [JsonProperty("bd")] public SabBody[] Bodies { get; set; } = new SabBody[0];
        [JsonProperty("mt")] public SabMeetingView Meeting { get; set; }
        [JsonProperty("ev")] public SabEventView Event { get; set; }
        [JsonProperty("seq")] public int Seq { get; set; }
        [JsonProperty("can")] public bool CanStart { get; set; }
        [JsonProperty("host")] public string HostName { get; set; } = string.Empty;
        [JsonProperty("ver")] public int Version { get; set; }

        public SabPlayerView FindPlayer(string id)
        {
            if (Players == null || string.IsNullOrEmpty(id)) return null;
            foreach (SabPlayerView p in Players)
                if (string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase)) return p;
            return null;
        }

        [JsonIgnore] public SabPlayerView Me { get { return FindPlayer(You); } }

        [JsonIgnore] public bool IsSaboteur { get { return string.Equals(Role, "saboteur", StringComparison.OrdinalIgnoreCase); } }
        [JsonIgnore] public bool IsLobby { get { return string.Equals(Phase, "lobby", StringComparison.OrdinalIgnoreCase); } }
        [JsonIgnore] public bool IsPlay { get { return string.Equals(Phase, "play", StringComparison.OrdinalIgnoreCase); } }
        [JsonIgnore] public bool IsMeeting { get { return string.Equals(Phase, "meeting", StringComparison.OrdinalIgnoreCase); } }
        [JsonIgnore] public bool IsEnded { get { return string.Equals(Phase, "ended", StringComparison.OrdinalIgnoreCase); } }

        public string ToJson()
        {
            return JsonConvert.SerializeObject(this, Settings);
        }

        public static SabotageSnapshot TryParse(string json)
        {
            if (string.IsNullOrWhiteSpace(json) || json.Length > MaxJsonLength) return null;
            try
            {
                SabotageSnapshot snap = JsonConvert.DeserializeObject<SabotageSnapshot>(json, Settings);
                if (snap == null || string.IsNullOrWhiteSpace(snap.Phase)) return null;
                snap.Phase = snap.Phase.Trim().ToLowerInvariant();
                if (snap.Players == null) snap.Players = new SabPlayerView[0];
                if (snap.Bodies == null) snap.Bodies = new SabBody[0];
                if (snap.Tasks == null) snap.Tasks = new int[0];
                if (snap.Done == null) snap.Done = new int[0];
                return snap;
            }
            catch
            {
                return null;
            }
        }
    }

    /// <summary>Small action payload sent from a guest to the host.</summary>
    public sealed class SabotageAction
    {
        private static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
        {
            Formatting = Formatting.None,
            NullValueHandling = NullValueHandling.Ignore,
            MissingMemberHandling = MissingMemberHandling.Ignore
        };

        [JsonProperty("do")] public string Do { get; set; }
        [JsonProperty("arg")] public string Arg { get; set; }

        public string ToJson()
        {
            return JsonConvert.SerializeObject(this, Settings);
        }

        public static SabotageAction TryParse(string json)
        {
            if (string.IsNullOrWhiteSpace(json) || json.Length > 256) return null;
            try
            {
                SabotageAction action = JsonConvert.DeserializeObject<SabotageAction>(json, Settings);
                if (action == null || string.IsNullOrWhiteSpace(action.Do)) return null;
                action.Do = action.Do.Trim().ToLowerInvariant();
                if (action.Arg != null)
                {
                    action.Arg = action.Arg.Trim();
                    if (action.Arg.Length > 48) action.Arg = action.Arg.Substring(0, 48);
                }
                if (action.Do != "move" && action.Do != "task" && action.Do != "kill" &&
                    action.Do != "report" && action.Do != "emergency" && action.Do != "vote" &&
                    action.Do != "leave")
                    return null;
                return action;
            }
            catch
            {
                return null;
            }
        }
    }

    /// <summary>
    /// Authoritative Sabotage match. The host runs the model; guests only render snapshots.
    /// Also owns lobby state so the same snapshot format works before and during a match.
    /// </summary>
    public sealed class SabotageGame
    {
        private readonly Random _rng;
        private readonly Dictionary<string, SabotagePlayer> _byId = new Dictionary<string, SabotagePlayer>(StringComparer.OrdinalIgnoreCase);
        private int _nextId = 2;

        public List<SabotagePlayer> Players { get; private set; } = new List<SabotagePlayer>();
        public string Phase { get; private set; } = "lobby";
        public string Winner { get; private set; } = string.Empty;
        public string EndReason { get; private set; } = string.Empty;

        public long NowMs { get; private set; }
        public long MeetingStartedAtMs { get; private set; }
        public long MeetingEndsAtMs { get; private set; }
        public long MeetingCooldownUntilMs { get; private set; }
        public string MeetingReason { get; private set; } = string.Empty;
        public string MeetingCalledById { get; private set; } = string.Empty;
        public string MeetingCalledByName { get; private set; } = string.Empty;
        public string MeetingVictimName { get; private set; } = string.Empty;
        public Dictionary<string, string> Votes { get; private set; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public List<SabBody> Bodies { get; private set; } = new List<SabBody>();

        public int DoneTotal { get; private set; }
        public int TotalTasks { get; private set; }
        public int EventSeq { get; private set; }
        public SabEventView LastEvent { get; private set; }
        public int Version { get; private set; }

        public SabotageGame(string hostName, Random rng = null)
        {
            _rng = rng ?? new Random();
            var host = new SabotagePlayer
            {
                Id = "p1",
                Name = UniqueName(CleanName(hostName, "Host"), null),
                Color = 0,
                IsHost = true,
                PeerId = null
            };
            Players.Add(host);
            _byId[host.Id] = host;
        }

        public SabotagePlayer HostPlayer { get { return Players.Count > 0 ? Players[0] : null; } }
        public bool IsLobby { get { return Phase == "lobby"; } }
        public bool IsLive { get { return Phase == "play" || Phase == "meeting"; } }
        public bool IsEnded { get { return Phase == "ended"; } }
        public bool CanStart { get { return Phase == "lobby" && Players.Count >= SabotageRules.MinPlayers && Players.Count <= SabotageRules.MaxPlayers; } }
        public Random Rng { get { return _rng; } }

        public SabotagePlayer Find(string playerId)
        {
            if (string.IsNullOrWhiteSpace(playerId)) return null;
            SabotagePlayer p;
            return _byId.TryGetValue(playerId, out p) ? p : null;
        }

        public SabotagePlayer FindByPeer(string peerId)
        {
            if (string.IsNullOrWhiteSpace(peerId)) return null;
            foreach (SabotagePlayer p in Players)
                if (!string.IsNullOrEmpty(p.PeerId) && string.Equals(p.PeerId, peerId, StringComparison.OrdinalIgnoreCase))
                    return p;
            return null;
        }

        public int AliveCrewCount()
        {
            int n = 0;
            foreach (SabotagePlayer p in Players) if (!p.IsSaboteur && p.Alive) n++;
            return n;
        }

        public int AliveSaboteurCount()
        {
            int n = 0;
            foreach (SabotagePlayer p in Players) if (p.IsSaboteur && p.Alive) n++;
            return n;
        }

        public bool IsAlive(string playerId)
        {
            SabotagePlayer p = Find(playerId);
            return p != null && p.Alive;
        }

        public bool HasBodyInRoom(string playerId, int room, out SabBody body)
        {
            body = null;
            foreach (SabBody b in Bodies)
            {
                if (b.Room == room) { body = b; return true; }
            }
            return false;
        }

        // ---------------------------------------------------------------- lobby

        public SabotagePlayer AddGuest(string peerId, string name)
        {
            if (Phase != "lobby" || string.IsNullOrWhiteSpace(peerId)) return null;
            if (Players.Count >= SabotageRules.MaxPlayers) return null;
            if (FindByPeer(peerId) != null) return null;
            var p = NewPlayer(CleanName(name, "Player"), peerId, false, false);
            return p;
        }

        /// <summary>Adds up to three local bots for the Demo Peer; the first bot carries the Demo peer id.</summary>
        public int AddDemoPeer(string peerId, string nickname)
        {
            if (Phase != "lobby" || string.IsNullOrWhiteSpace(peerId)) return 0;
            if (FindByPeer(peerId) != null) return 0;
            int slots = Math.Min(3, SabotageRules.MaxPlayers - Players.Count);
            int added = 0;
            string[] extraNames = { "Pip", "Nova" };
            for (int i = 0; i < slots; i++)
            {
                string raw = i == 0 ? CleanName(nickname, "Demo Peer") : extraNames[i - 1];
                SabotagePlayer bot = NewPlayer(UniqueName(raw, null), i == 0 ? peerId : null, false, true);
                if (bot != null) added++;
            }
            return added;
        }

        private SabotagePlayer NewPlayer(string name, string peerId, bool isHost, bool isBot)
        {
            var p = new SabotagePlayer
            {
                Id = "p" + _nextId++,
                Name = UniqueName(name, null),
                PeerId = peerId,
                IsHost = isHost,
                IsBot = isBot,
                Color = NextColor()
            };
            Players.Add(p);
            _byId[p.Id] = p;
            Version++;
            return p;
        }

        private int NextColor()
        {
            var used = new HashSet<int>();
            foreach (SabotagePlayer p in Players) used.Add(p.Color);
            for (int i = 0; i < 8; i++) if (!used.Contains(i)) return i;
            return 0;
        }

        private static string CleanName(string name, string fallback)
        {
            string value = (name ?? string.Empty).Trim();
            if (value.Length == 0) value = fallback;
            if (value.Length > 24) value = value.Substring(0, 24);
            return value;
        }

        private string UniqueName(string name, string ignorePlayerId)
        {
            string candidate = name;
            int n = 2;
            while (Players.Any(p => !string.Equals(p.Id, ignorePlayerId, StringComparison.OrdinalIgnoreCase) &&
                                    string.Equals(p.Name, candidate, StringComparison.OrdinalIgnoreCase)))
            {
                string suffix = " " + n;
                int room = Math.Max(1, 24 - suffix.Length);
                candidate = (name.Length > room ? name.Substring(0, room) : name) + suffix;
                n++;
            }
            return candidate;
        }

        public bool RemoveLobbyGuest(string playerId)
        {
            if (Phase != "lobby") return false;
            SabotagePlayer p = Find(playerId);
            if (p == null || p.IsHost) return false;
            Remove(p);
            Version++;
            return true;
        }

        public bool RemoveLobbyBots(string peerId = null)
        {
            if (Phase != "lobby") return false;
            bool removed = false;
            for (int i = Players.Count - 1; i >= 0; i--)
            {
                SabotagePlayer p = Players[i];
                if (!p.IsBot) continue;
                if (peerId != null && p.PeerId != null && !string.Equals(p.PeerId, peerId, StringComparison.OrdinalIgnoreCase))
                    continue;
                Remove(p);
                removed = true;
            }
            if (removed) Version++;
            return removed;
        }

        private void Remove(SabotagePlayer p)
        {
            Players.Remove(p);
            _byId.Remove(p.Id);
            Votes.Remove(p.Id);
        }

        public bool Start(long nowMs)
        {
            if (!CanStart) return false;
            NowMs = nowMs;
            int saboteurIndex = _rng.Next(Players.Count);
            for (int i = 0; i < Players.Count; i++)
            {
                SabotagePlayer p = Players[i];
                p.IsSaboteur = i == saboteurIndex;
                p.Alive = true;
                p.DeathKnown = false;
                p.EmergencyUsed = false;
                p.Room = SabotageRules.HubRoom;
                p.Done.Clear();
                p.Tasks = PickTasks();
                p.KillReadyAtMs = p.IsSaboteur ? nowMs + SabotageRules.InitialKillCooldownMs : 0;
                p.NextBotActionAtMs = nowMs + _rng.Next(700, 1700);
            }
            int crewCount = Players.Count(p => !p.IsSaboteur);
            TotalTasks = crewCount * SabotageRules.TasksPerPlayer;
            DoneTotal = 0;
            TotalTasks = Math.Max(1, TotalTasks);
            Bodies.Clear();
            Votes.Clear();
            MeetingCooldownUntilMs = 0;
            MeetingReason = string.Empty;
            MeetingCalledById = string.Empty;
            MeetingCalledByName = string.Empty;
            MeetingVictimName = string.Empty;
            MeetingEndsAtMs = 0;
            Winner = string.Empty;
            EndReason = string.Empty;
            Phase = "play";
            RaiseEvent("start", HostPlayer != null ? HostPlayer.Name : string.Empty, string.Empty, string.Empty);
            Version++;
            return true;
        }

        private List<int> PickTasks()
        {
            var ids = new List<int>();
            for (int i = 0; i < SabotageRules.Tasks.Length; i++) ids.Add(i);
            for (int i = ids.Count - 1; i > 0; i--)
            {
                int j = _rng.Next(i + 1);
                int tmp = ids[i]; ids[i] = ids[j]; ids[j] = tmp;
            }
            return ids.Take(Math.Min(SabotageRules.TasksPerPlayer, ids.Count)).ToList();
        }

        /// <summary>Keeps the current roster (host, connected guests, bots) and returns to the lobby.</summary>
        public void ResetToLobby()
        {
            Phase = "lobby";
            Winner = string.Empty;
            EndReason = string.Empty;
            LastEvent = null;
            Bodies.Clear();
            Votes.Clear();
            DoneTotal = 0;
            TotalTasks = 0;
            MeetingCooldownUntilMs = 0;
            MeetingReason = string.Empty;
            MeetingCalledById = string.Empty;
            MeetingCalledByName = string.Empty;
            MeetingVictimName = string.Empty;
            MeetingEndsAtMs = 0;
            foreach (SabotagePlayer p in Players)
            {
                p.IsSaboteur = false;
                p.Alive = true;
                p.DeathKnown = false;
                p.EmergencyUsed = false;
                p.Room = SabotageRules.HubRoom;
                p.Tasks.Clear();
                p.Done.Clear();
                p.KillReadyAtMs = 0;
                p.NextBotActionAtMs = 0;
            }
            Version++;
        }

        // ---------------------------------------------------------------- play actions

        public bool TryMove(string playerId, int room)
        {
            if (Phase != "play" || !SabotageRules.IsValidRoom(room)) return false;
            SabotagePlayer p = Find(playerId);
            if (p == null) return false;
            if (!p.Alive && p.IsSaboteur) return false;
            if (p.Room == room || !SabotageRules.AreAdjacent(p.Room, room)) return false;
            p.Room = room;
            Version++;
            return true;
        }

        public bool TryDoTask(string playerId, int taskId)
        {
            if (Phase != "play") return false;
            SabotagePlayer p = Find(playerId);
            if (p == null) return false;
            if (!p.Alive && p.IsSaboteur) return false;
            if (!p.Tasks.Contains(taskId) || p.Done.Contains(taskId)) return false;
            SabTaskDef def = SabotageRules.Task(taskId);
            if (def == null || p.Room != def.Room) return false;

            p.Done.Add(taskId);
            if (!p.IsSaboteur)
            {
                DoneTotal++;
                if (DoneTotal >= TotalTasks && TotalTasks > 0)
                {
                    Version++;
                    EndGame("crew", "tasks");
                    return true;
                }
            }
            Version++;
            return true;
        }

        public bool TryKill(string playerId, string targetId)
        {
            if (Phase != "play") return false;
            SabotagePlayer killer = Find(playerId);
            SabotagePlayer target = Find(targetId);
            if (killer == null || target == null) return false;
            if (!killer.IsSaboteur || !killer.Alive) return false;
            if (target.IsSaboteur || !target.Alive) return false;
            if (killer.Room != target.Room) return false;
            if (NowMs < killer.KillReadyAtMs) return false;

            target.Alive = false;
            target.DeathKnown = false;
            var body = new SabBody { Room = target.Room, VictimId = target.Id, VictimName = target.Name };
            foreach (SabotagePlayer p in Players)
            {
                if (p.Alive && !p.IsSaboteur && p.Id != target.Id && p.Room == target.Room)
                    body.Witnesses.Add(p.Id);
            }
            Bodies.Add(body);
            killer.KillReadyAtMs = NowMs + SabotageRules.KillCooldownMs;
            Version++;
            if (ParityReached()) EndGame("saboteur", "parity");
            return true;
        }

        public bool TryReport(string playerId, string victimId)
        {
            if (Phase != "play") return false;
            SabotagePlayer caller = Find(playerId);
            if (caller == null || !caller.Alive) return false;
            SabBody found = null;
            foreach (SabBody b in Bodies)
            {
                if (b.Room != caller.Room) continue;
                if (!string.IsNullOrEmpty(victimId) && !string.Equals(b.VictimId, victimId, StringComparison.OrdinalIgnoreCase))
                    continue;
                found = b;
                break;
            }
            if (found == null) return false;
            StartMeeting("body", caller, found.VictimName, NowMs);
            return true;
        }

        public bool TryEmergency(string playerId)
        {
            if (Phase != "play") return false;
            SabotagePlayer caller = Find(playerId);
            if (caller == null || !caller.Alive) return false;
            if (caller.Room != SabotageRules.HubRoom) return false;
            if (caller.EmergencyUsed) return false;
            if (NowMs < MeetingCooldownUntilMs) return false;
            caller.EmergencyUsed = true;
            StartMeeting("emergency", caller, string.Empty, NowMs);
            return true;
        }

        private void StartMeeting(string reason, SabotagePlayer caller, string victimName, long nowMs)
        {
            NowMs = nowMs;
            Bodies.Clear();
            foreach (SabotagePlayer p in Players)
                if (!p.Alive) p.DeathKnown = true;
            Votes.Clear();
            MeetingReason = reason;
            MeetingCalledById = caller.Id;
            MeetingCalledByName = caller.Name;
            MeetingVictimName = victimName ?? string.Empty;
            MeetingStartedAtMs = nowMs;
            MeetingEndsAtMs = nowMs + SabotageRules.MeetingDurationMs;
            Phase = "meeting";
            RaiseEvent(reason == "body" ? "report" : "emergency", caller.Name, victimName ?? string.Empty, string.Empty);
            foreach (SabotagePlayer p in Players)
                p.NextBotActionAtMs = nowMs + _rng.Next(1200, 2400);
            Version++;
        }

        public bool TryVote(string playerId, string target)
        {
            if (Phase != "meeting") return false;
            SabotagePlayer voter = Find(playerId);
            if (voter == null || !voter.Alive) return false;
            if (string.IsNullOrWhiteSpace(target)) return false;
            target = target.Trim();
            if (string.Equals(target, "skip", StringComparison.OrdinalIgnoreCase))
            {
                target = "skip";
            }
            else
            {
                SabotagePlayer voted = Find(target);
                if (voted == null || !voted.Alive || voted.Id == voter.Id) return false;
                target = voted.Id;
            }
            Votes[voter.Id] = target;
            Version++;
            if (AllAliveVoted()) ResolveMeeting(NowMs);
            return true;
        }

        public bool AllAliveVoted()
        {
            int alive = 0;
            foreach (SabotagePlayer p in Players)
            {
                if (!p.Alive) continue;
                alive++;
                if (!Votes.ContainsKey(p.Id)) return false;
            }
            return alive > 0;
        }

        private void ResolveMeeting(long nowMs)
        {
            if (Phase != "meeting") return;
            NowMs = nowMs;
            var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            counts["skip"] = 0;
            foreach (SabotagePlayer p in Players)
                if (p.Alive) counts[p.Id] = 0;
            foreach (KeyValuePair<string, string> vote in Votes)
            {
                int current;
                if (counts.TryGetValue(vote.Value, out current)) counts[vote.Value] = current + 1;
            }
            int max = 0;
            foreach (int value in counts.Values) if (value > max) max = value;
            var top = new List<string>();
            foreach (KeyValuePair<string, int> kv in counts) if (kv.Value == max) top.Add(kv.Key);

            Votes.Clear();
            Bodies.Clear();
            MeetingEndsAtMs = 0;

            if (top.Count == 1 && !string.Equals(top[0], "skip", StringComparison.OrdinalIgnoreCase))
            {
                SabotagePlayer target = Find(top[0]);
                if (target != null)
                {
                    target.Alive = false;
                    target.DeathKnown = true;
                    bool wasSaboteur = target.IsSaboteur;
                    RaiseEvent("eject", target.Name, string.Empty, wasSaboteur ? "saboteur" : "crew");
                    if (wasSaboteur)
                    {
                        EndGame("crew", "ejected");
                        return;
                    }
                    if (ParityReached())
                    {
                        EndGame("saboteur", "parity");
                        return;
                    }
                    ResumeAfterMeeting(nowMs);
                    return;
                }
            }

            RaiseEvent("tie", string.Empty, string.Empty, string.Empty);
            ResumeAfterMeeting(nowMs);
        }

        private void ResumeAfterMeeting(long nowMs)
        {
            Phase = "play";
            Votes.Clear();
            MeetingCooldownUntilMs = nowMs + SabotageRules.MeetingCooldownMs;
            foreach (SabotagePlayer p in Players)
            {
                if (p.Alive) p.Room = SabotageRules.HubRoom;
                if (p.IsSaboteur && p.Alive)
                    p.KillReadyAtMs = Math.Max(p.KillReadyAtMs, nowMs + SabotageRules.KillResetAfterMeetingMs);
                p.NextBotActionAtMs = nowMs + _rng.Next(1000, 2200);
            }
            Version++;
        }

        private bool ParityReached()
        {
            int sab = AliveSaboteurCount();
            int crew = AliveCrewCount();
            return sab > 0 && crew <= sab;
        }

        public void Tick(long nowMs)
        {
            NowMs = nowMs;
            if (Phase != "meeting") return;
            if (nowMs >= MeetingEndsAtMs || AllAliveVoted()) ResolveMeeting(nowMs);
        }

        private void EndGame(string winner, string reason)
        {
            if (Phase == "ended") return;
            Phase = "ended";
            Winner = winner ?? string.Empty;
            EndReason = reason ?? string.Empty;
            Votes.Clear();
            Bodies.Clear();
            MeetingEndsAtMs = 0;
            foreach (SabotagePlayer p in Players) p.DeathKnown = true;
            Version++;
        }

        public void ForceEnd(string reason, long nowMs)
        {
            NowMs = nowMs;
            if (Phase == "ended") return;
            EndGame(string.Empty, reason ?? "host-left");
        }

        /// <summary>
        /// Removes a player who disconnected or left. In a live match a departed saboteur hands
        /// the crew the win; a departed crewmate's unfinished tasks are removed from the total.
        /// </summary>
        public bool PlayerLeft(string playerId, long nowMs, out string name)
        {
            name = string.Empty;
            SabotagePlayer p = Find(playerId);
            if (p == null || p.IsHost) return false;
            name = p.Name;
            if (Phase == "lobby" || Phase == "ended")
            {
                Remove(p);
                Version++;
                return true;
            }

            bool wasSaboteur = p.IsSaboteur;
            int pending = 0;
            foreach (int id in p.Tasks) if (!p.Done.Contains(id)) pending++;
            Remove(p);

            RaiseEvent("leave", name, string.Empty, string.Empty);
            if (wasSaboteur)
            {
                EndGame("crew", "saboteur-left");
                return true;
            }

            TotalTasks = Math.Max(DoneTotal, TotalTasks - pending);
            if (ParityReached())
            {
                EndGame("saboteur", "parity");
                return true;
            }
            if (TotalTasks > 0 && DoneTotal >= TotalTasks)
            {
                EndGame("crew", "tasks");
                return true;
            }
            if (Phase == "meeting" && AllAliveVoted()) ResolveMeeting(nowMs);
            Version++;
            return true;
        }

        private void RaiseEvent(string kind, string a, string b, string role)
        {
            EventSeq++;
            LastEvent = new SabEventView
            {
                Seq = EventSeq,
                Kind = kind ?? string.Empty,
                A = a ?? string.Empty,
                B = b ?? string.Empty,
                Role = role ?? string.Empty
            };
        }

        // ---------------------------------------------------------------- snapshots

        /// <summary>
        /// Whether a viewer is kept in the dark about another player's death. Crew who saw
        /// the body (same room or witnessed the kill) and ghosts always know the truth.
        /// </summary>
        private bool IsDeathHidden(SabotagePlayer viewer, SabotagePlayer other)
        {
            if (viewer == null || other == null || other.Id == viewer.Id) return false;
            if (viewer.IsSaboteur || !viewer.Alive) return false;
            if (other.Alive || other.DeathKnown) return false;
            foreach (SabBody b in Bodies)
            {
                if (!string.Equals(b.VictimId, other.Id, StringComparison.OrdinalIgnoreCase)) continue;
                if (b.Room == viewer.Room || b.Witnesses.Contains(viewer.Id)) return false;
            }
            return true;
        }

        public SabotageSnapshot BuildSnapshot(string forPlayerId)
        {
            SabotagePlayer me = Find(forPlayerId);
            bool lobby = Phase == "lobby";
            bool ended = Phase == "ended";
            var snap = new SabotageSnapshot
            {
                Phase = Phase,
                Winner = Winner,
                Reason = EndReason,
                You = me != null ? me.Id : (forPlayerId ?? string.Empty),
                Role = lobby || me == null ? string.Empty : (me.IsSaboteur ? "saboteur" : "crew"),
                Tasks = lobby || me == null ? new int[0] : me.Tasks.ToArray(),
                Done = lobby || me == null ? new int[0] : me.Done.ToArray(),
                KillLeftMs = me != null && me.IsSaboteur && me.Alive && Phase == "play"
                    ? Math.Max(0L, me.KillReadyAtMs - NowMs) : 0L,
                MeetingLeftMs = Phase == "meeting" ? Math.Max(0L, MeetingEndsAtMs - NowMs) : 0L,
                MeetingCooldownMs = Phase == "play" ? Math.Max(0L, MeetingCooldownUntilMs - NowMs) : 0L,
                EmergencyUsed = me != null && me.EmergencyUsed,
                DoneTotal = lobby ? 0 : DoneTotal,
                TotalTasks = lobby ? 0 : TotalTasks,
                Seq = EventSeq,
                Event = lobby ? null : LastEvent,
                CanStart = CanStart,
                HostName = HostPlayer != null ? HostPlayer.Name : string.Empty,
                Version = Version
            };

            var players = new List<SabPlayerView>();
            foreach (SabotagePlayer p in Players)
            {
                bool hidden = !lobby && !ended && IsDeathHidden(me, p);
                bool aliveView = p.Alive || hidden;
                players.Add(new SabPlayerView
                {
                    Id = p.Id,
                    Name = p.Name,
                    Color = p.Color,
                    Room = p.Room,
                    Alive = aliveView,
                    Host = p.IsHost,
                    Bot = p.IsBot,
                    Hidden = hidden
                });
            }
            snap.Players = players.ToArray();

            var bodies = new List<SabBody>();
            if (Phase == "play" && me != null)
            {
                foreach (SabBody b in Bodies)
                {
                    if (me.IsSaboteur || !me.Alive || b.Room == me.Room)
                        bodies.Add(new SabBody { Room = b.Room, VictimId = b.VictimId, VictimName = b.VictimName });
                }
            }
            snap.Bodies = bodies.ToArray();

            if (Phase == "meeting")
            {
                var voted = new List<string>();
                foreach (KeyValuePair<string, string> kv in Votes)
                {
                    SabotagePlayer voter = Find(kv.Key);
                    if (voter != null && voter.Alive) voted.Add(voter.Id);
                }
                string yourVote = null;
                if (me != null) Votes.TryGetValue(me.Id, out yourVote);
                snap.Meeting = new SabMeetingView
                {
                    CalledById = MeetingCalledById,
                    CalledByName = MeetingCalledByName,
                    Reason = MeetingReason,
                    VictimName = MeetingVictimName,
                    VotedBy = voted.ToArray(),
                    YourVote = yourVote
                };
            }
            return snap;
        }

        /// <summary>Snapshot for a peer's lobby/game connection; prefers the player that owns that peer id.</summary>
        public SabotageSnapshot BuildSnapshotForPeer(string peerId)
        {
            SabotagePlayer p = FindByPeer(peerId);
            return BuildSnapshot(p != null ? p.Id : (HostPlayer != null ? HostPlayer.Id : "p1"));
        }
    }

    /// <summary>Host-side AI for bots added through the Demo Peer. Runs inside the host process.</summary>
    public static class SabotageBot
    {
        public static bool Step(SabotageGame game, long nowMs)
        {
            if (game == null) return false;
            if (game.Phase != "play" && game.Phase != "meeting") return false;
            game.Tick(nowMs);
            if (game.Phase != "play" && game.Phase != "meeting") return false;

            bool changed = false;
            foreach (SabotagePlayer bot in game.Players.ToList())
            {
                if (!bot.IsBot) continue;
                if (game.Phase != "play" && game.Phase != "meeting") break;
                if (nowMs < bot.NextBotActionAtMs) continue;

                if (game.Phase == "meeting")
                {
                    if (!bot.Alive || game.Votes.ContainsKey(bot.Id))
                    {
                        bot.NextBotActionAtMs = nowMs + 400;
                        continue;
                    }
                    // Give the human at least nine seconds to read the meeting before bots lock in.
                    bool humanPending = false;
                    foreach (SabotagePlayer p in game.Players)
                        if (!p.IsBot && p.Alive && !game.Votes.ContainsKey(p.Id)) { humanPending = true; break; }
                    if (humanPending && nowMs < game.MeetingStartedAtMs + 9000)
                    {
                        bot.NextBotActionAtMs = nowMs + 400;
                        continue;
                    }
                    string target = ChooseVote(game, bot);
                    if (game.TryVote(bot.Id, target))
                    {
                        changed = true;
                        if (game.Phase != "meeting") break;
                    }
                    bot.NextBotActionAtMs = nowMs + game.Rng.Next(1400, 3200);
                    continue;
                }

                if (!bot.Alive && bot.IsSaboteur) continue;

                if (bot.IsSaboteur)
                {
                    if (nowMs >= bot.KillReadyAtMs)
                    {
                        var prey = new List<SaboteurTarget>();
                        foreach (SabotagePlayer p in game.Players)
                            if (!p.IsSaboteur && p.Alive && p.Room == bot.Room) prey.Add(new SaboteurTarget(p));
                        if (prey.Count > 0)
                        {
                            SabotagePlayer victim = prey[game.Rng.Next(prey.Count)].Player;
                            if (game.TryKill(bot.Id, victim.Id))
                            {
                                changed = true;
                                bot.NextBotActionAtMs = nowMs + game.Rng.Next(1200, 2200);
                                if (game.Phase != "play") break;
                                continue;
                            }
                        }
                    }

                    SabotagePlayer nearest = null;
                    int bestDist = 999;
                    foreach (SabotagePlayer p in game.Players)
                    {
                        if (p.IsSaboteur || !p.Alive) continue;
                        int dist = SabotageRules.PathLength(bot.Room, p.Room);
                        if (dist < bestDist) { bestDist = dist; nearest = p; }
                    }
                    if (nearest != null)
                    {
                        int next = SabotageRules.NextStepToward(bot.Room, nearest.Room);
                        if (next != bot.Room && game.TryMove(bot.Id, next)) changed = true;
                    }
                    bot.NextBotActionAtMs = nowMs + game.Rng.Next(550, 1000);
                    continue;
                }

                // Crew bot (including ghosts): walk to the nearest unfinished task and complete it.
                SabTaskDef nextTask = null;
                int bestTaskDist = 999;
                foreach (int id in bot.Tasks)
                {
                    if (bot.Done.Contains(id)) continue;
                    SabTaskDef def = SabotageRules.Task(id);
                    if (def == null) continue;
                    int dist = SabotageRules.PathLength(bot.Room, def.Room);
                    if (dist < bestTaskDist) { bestTaskDist = dist; nextTask = def; }
                }
                if (nextTask == null)
                {
                    bot.NextBotActionAtMs = nowMs + 3000;
                    continue;
                }
                if (nextTask.Room == bot.Room)
                {
                    if (game.TryDoTask(bot.Id, nextTask.Id))
                    {
                        changed = true;
                        // A short breather between tasks keeps bots from sprinting through the whole list.
                        bot.NextBotActionAtMs = nowMs + game.Rng.Next(2700, 4500);
                    }
                    else
                    {
                        bot.NextBotActionAtMs = nowMs + 800;
                    }
                    continue;
                }
                int step = SabotageRules.NextStepToward(bot.Room, nextTask.Room);
                if (step != bot.Room && game.TryMove(bot.Id, step)) changed = true;
                bot.NextBotActionAtMs = nowMs + (bot.Alive
                    ? game.Rng.Next(1400, 2400)
                    : game.Rng.Next(1600, 2800));
            }
            return changed;
        }

        private sealed class SaboteurTarget
        {
            public SabotagePlayer Player;
            public SaboteurTarget(SabotagePlayer player) { Player = player; }
        }

        private static string ChooseVote(SabotageGame game, SabotagePlayer bot)
        {
            var targets = new List<string>();
            foreach (SabotagePlayer p in game.Players)
            {
                if (!p.Alive || p.Id == bot.Id) continue;
                if (bot.IsSaboteur && p.IsSaboteur) continue;
                targets.Add(p.Id);
            }
            if (targets.Count == 0) return "skip";
            if (!bot.IsSaboteur && game.Rng.Next(100) < 18) return "skip";
            return targets[game.Rng.Next(targets.Count)];
        }
    }
}
