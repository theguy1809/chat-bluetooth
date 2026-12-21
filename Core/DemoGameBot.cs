using System;
using System.Threading.Tasks;

namespace BluetoothChat
{
    /// <summary>
    /// Scripted game opponent for the built-in Demo Peer. The bot is always the guest
    /// (player 2) and answers invites, moves and rematch resets over the real GAME protocol.
    /// </summary>
    internal sealed class DemoGameBot
    {
        private readonly string _botId;
        private readonly string _nickname;
        private readonly string _appId;
        private readonly Func<Frame, Task> _send;
        private readonly Random _rng = new Random();

        private BoardGame _game;
        private GameKind _kind;
        private string _opponentId;

        public DemoGameBot(string botId, string nickname, string appId, Func<Frame, Task> send)
        {
            _botId = botId;
            _nickname = nickname;
            _appId = appId;
            _send = send;
        }

        public async Task HandleAsync(Frame frame, GameMessage msg)
        {
            if (msg == null || string.IsNullOrWhiteSpace(msg.Action)) return;
            string sender = string.IsNullOrWhiteSpace(frame.SenderId) ? _appId : frame.SenderId;
            string action = msg.Action.ToLowerInvariant();

            switch (action)
            {
                case GameActions.Invite:
                    GameKind kind;
                    if (!GameKinds.TryParse(msg.Game, out kind))
                    {
                        await ReplyAsync(GameActions.Decline, null, sender, null, "unsupported").ConfigureAwait(false);
                        return;
                    }
                    await Task.Delay(300).ConfigureAwait(false);
                    _kind = kind;
                    _game = GameKinds.Create(kind);
                    _opponentId = sender;
                    await ReplyAsync(GameActions.Accept, GameKinds.ToWire(kind), sender, null).ConfigureAwait(false);
                    break;

                case GameActions.Move:
                    if (_game == null || _game.IsOver) return;
                    if (!string.Equals(sender, _opponentId, StringComparison.OrdinalIgnoreCase)) return;
                    if (_game.CurrentPlayer != BoardGame.PlayerHost) return;
                    if (!_game.TryApplyMove(msg.Move ?? string.Empty)) return;
                    if (_game.IsOver) return;

                    await Task.Delay(450 + _rng.Next(350)).ConfigureAwait(false);
                    if (_game.CurrentPlayer != BoardGame.PlayerGuest) return;
                    string reply = GameBot.ChooseMove(_game, BoardGame.PlayerGuest);
                    if (reply == null) return;
                    if (_game.TryApplyMove(reply))
                        await ReplyAsync(GameActions.Move, null, sender, reply).ConfigureAwait(false);
                    break;

                case GameActions.Resign:
                    _game = null;
                    break;

                case GameActions.Rematch:
                    // The bot resigns by clearing _game, so a rematch must recreate it from _kind.
                    _game = GameKinds.Create(_kind);
                    break;

                case GameActions.RematchRequest:
                    break;

                case GameActions.Cancel:
                case GameActions.Decline:
                    _game = null;
                    break;
            }
        }

        private Task ReplyAsync(string action, string game, string targetId, string move, string note = null)
        {
            var reply = new GameMessage
            {
                Action = action,
                Game = game,
                From = _nickname,
                Move = move,
                Note = note
            };
            return _send(Protocol.Game(_botId, _nickname, string.IsNullOrWhiteSpace(targetId) ? _appId : targetId, reply.ToJson()));
        }
    }
}
