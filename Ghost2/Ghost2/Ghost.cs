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
        // Jugadores con permiso ghostonjoin que aún no han hecho su primer spawn
        private readonly HashSet<int> ghostOnJoin = new HashSet<int>();
        // Cuenta atrás (en frames, 60 = 1 segundo) para activar el ghost tras el spawn
        private readonly Dictionary<int, int> countdown = new Dictionary<int, int>();
        // Contador de frames para enviar el mapa a los ghosts
        private int tick = 0;

        public Ghost(Main game) : base(game) { }

        public override void Initialize()
        {
            Commands.ChatCommands.Add(new Command("ghost.ghost", OnGhost, "ghost", "vanish"));
            ServerApi.Hooks.NetSendData.Register(this, OnSendData);
            ServerApi.Hooks.ServerLeave.Register(this, OnLeave);
            ServerApi.Hooks.GameUpdate.Register(this, OnUpdate);
            PlayerHooks.PlayerPostLogin += OnPostLogin;
            GetDataHandlers.PlayerSpawn += OnSpawn;
        }

        void OnGhost(CommandArgs args)
        {
            ToggleGhost(args.Player);
        }

        // Activa o desactiva el ghost de un jugador
        void ToggleGhost(TSPlayer player)
        {
            int i = Projectile.NewProjectile(Projectile.GetNoneSource(), player.LastNetPosition.X, player.LastNetPosition.Y, 0f, 0f, 0, 0, 0f, 16, 0f, 0f);
            Main.projectile[i].timeLeft = 0;
            NetMessage.SendData((int)PacketTypes.ProjectileNew, -1, -1, null, i);
            player.TPlayer.active = !player.TPlayer.active;

            if (player.TPlayer.active) ghosted.Remove(player.Index);
            else ghosted.Add(player.Index);

            NetMessage.SendData((int)PacketTypes.PlayerActive, -1, player.Index, null, player.Index, player.TPlayer.active.GetHashCode());

            if (player.TPlayer.active)
            {
                NetMessage.SendData((int)PacketTypes.PlayerInfo, -1, player.Index, null, player.Index);
                NetMessage.SendData((int)PacketTypes.PlayerUpdate, -1, player.Index, null, player.Index);
            }
            player.SendSuccessMessage($"{(player.TPlayer.active ? "Dis" : "En")}abled Ghost.");
        }

        // Al iniciar sesión, marca permisos de entrada/salida silenciosa y ghost al entrar
        void OnPostLogin(PlayerPostLoginEventArgs e)
        {
            if (e.Player.HasPermission("ghost.silentjoin"))
                e.Player.SilentJoinInProgress = true;
            if (e.Player.HasPermission("ghost.silentleave"))
                e.Player.SilentKickInProgress = true;
            if (e.Player.HasPermission("ghost.ghostonjoin"))
                ghostOnJoin.Add(e.Player.Index);
        }

        // Primer spawn: inicia la cuenta atrás de 2 segundos para activar el ghost
        void OnSpawn(object sender, GetDataHandlers.SpawnEventArgs e)
        {
            if (ghostOnJoin.Remove(e.Player.Index))
                countdown[e.Player.Index] = 120;
        }

        // Cada frame: cuentas atrás del ghost al entrar, y envío del mapa a los ghosts
        void OnUpdate(EventArgs args)
        {
            // Mientras estás en ghost el servidor no te manda el mapa, así que lo enviamos nosotros
            tick++;
            if (tick >= 30)
            {
                tick = 0;
                foreach (int idx in ghosted)
                {
                    TSPlayer g = TShock.Players[idx];
                    if (g != null)
                        RemoteClient.CheckSection(idx, g.LastNetPosition);
                }
            }

            if (countdown.Count == 0) return;
            foreach (int idx in new List<int>(countdown.Keys))
            {
                countdown[idx]--;
                if (countdown[idx] > 0) continue;
                countdown.Remove(idx);
                TSPlayer p = TShock.Players[idx];
                if (p != null && p.TPlayer.active)
                    ToggleGhost(p);
            }
        }

        // Limpia al jugador que sale
        void OnLeave(LeaveEventArgs args)
        {
            ghosted.Remove(args.Who);
            ghostOnJoin.Remove(args.Who);
            countdown.Remove(args.Who);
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
                ServerApi.Hooks.GameUpdate.Deregister(this, OnUpdate);
                PlayerHooks.PlayerPostLogin -= OnPostLogin;
                GetDataHandlers.PlayerSpawn -= OnSpawn;
            }
            base.Dispose(disposing);
        }
    }
}
