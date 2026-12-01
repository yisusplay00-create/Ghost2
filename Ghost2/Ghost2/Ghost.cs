using System;
using System.Collections.Generic;
using System.Reflection;
using Terraria;
using TerrariaApi.Server;
using TShockAPI;
using TShockAPI.Hooks;

namespace Ghost
{
    [ApiVersion(2, 1)]
    public class Ghost : TerrariaPlugin
    {
        public override string Name => "Ghost";
        public override string Author => "SirApples";
        public override string Description => "Admins invisibles, con entrada y salida silenciosa.";
        public override Version Version => Assembly.GetExecutingAssembly().GetName().Version;

        // Jugadores que están en modo ghost ahora mismo
        private readonly HashSet<int> ghosted = new HashSet<int>();

        public Ghost(Main game) : base(game) { }

        public override void Initialize()
        {
            Commands.ChatCommands.Add(new Command("ghost.ghost", OnGhost, "ghost", "vanish"));
            ServerApi.Hooks.NetSendData.Register(this, OnSendData);
            ServerApi.Hooks.ServerLeave.Register(this, OnLeave);
            PlayerHooks.PlayerPostLogin += OnPostLogin;
        }

        void OnGhost(CommandArgs args)
        {
            int i = Projectile.NewProjectile(Projectile.GetNoneSource(), args.Player.LastNetPosition.X, args.Player.LastNetPosition.Y, 0f, 0f, 0, 0, 0f, 16, 0f, 0f);
            Main.projectile[i].timeLeft = 0;
            NetMessage.SendData((int)PacketTypes.ProjectileNew, -1, -1, null, i);
            args.TPlayer.active = !args.TPlayer.active;

            if (args.TPlayer.active) ghosted.Remove(args.Player.Index);
            else ghosted.Add(args.Player.Index);

            NetMessage.SendData((int)PacketTypes.PlayerActive, -1, args.Player.Index, null, args.Player.Index, args.TPlayer.active.GetHashCode());

            if (args.TPlayer.active)
            {
                NetMessage.SendData((int)PacketTypes.PlayerInfo, -1, args.Player.Index, null, args.Player.Index);
                NetMessage.SendData((int)PacketTypes.PlayerUpdate, -1, args.Player.Index, null, args.Player.Index);
            }
            args.Player.SendSuccessMessage($"{(args.TPlayer.active ? "Dis" : "En")}abled Ghost.");
        }

        // Al iniciar sesión, marca al jugador para que TShock no anuncie su entrada/salida
        void OnPostLogin(PlayerPostLoginEventArgs e)
        {
            if (e.Player.HasPermission("ghost.silentjoin"))
                e.Player.SilentJoinInProgress = true;
            if (e.Player.HasPermission("ghost.silentleave"))
                e.Player.SilentKickInProgress = true;
        }

        // Si un ghost sale, deja de estar en la lista
        void OnLeave(LeaveEventArgs args)
        {
            ghosted.Remove(args.Who);
        }

        // Evita que el servidor vuelva a mostrar a un ghost cuando entra otro jugador
        void OnSendData(SendDataEventArgs args)
        {
            if (args.Handled || args.MsgId != PacketTypes.PlayerActive) return;
            if (!ghosted.Contains(args.number)) return;
            if (args.remoteClient == args.number) return;
            if (args.number2 != 0f) args.Handled = true;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                ServerApi.Hooks.NetSendData.Deregister(this, OnSendData);
                ServerApi.Hooks.ServerLeave.Deregister(this, OnLeave);
                PlayerHooks.PlayerPostLogin -= OnPostLogin;
            }
            base.Dispose(disposing);
        }
    }
}
