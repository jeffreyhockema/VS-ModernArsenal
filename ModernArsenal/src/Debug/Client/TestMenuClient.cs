using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;

namespace ModernArsenal.Debug.Client
{
    /// <summary>
    /// CLIENT side of the test menu: hotkey (F8, rebindable), dialog, dummy overlay renderer and the network handlers.
    /// One instance per client; everything it owns is released in <see cref="Dispose"/> and on leaving the world.
    /// </summary>
    public sealed class TestMenuClient : IDisposable
    {
        private readonly ICoreClientAPI capi;
        private readonly IClientNetworkChannel channel;
        private GuiDialogTestMenu dialog;
        private DummyOverlayRenderer overlay;
        /// <summary>v052-soundtest: the sound test session (panel, HUD strip, hotkeys).</summary>
        public SoundTestClient SoundTest { get; private set; }
        private bool disposed;

        public TestMenuClient(ICoreClientAPI capi)
        {
            this.capi = capi;
            channel = capi.Network.GetChannel(TestMenuIds.Channel);

            capi.Input.RegisterHotKey(TestMenuIds.Hotkey, Lang.Get("modernarsenal:hotkey-testmenu"), GlKeys.F8, HotkeyType.GUIOrOtherControls);

            dialog = new GuiDialogTestMenu(capi, this);
            capi.Gui.RegisterDialog(dialog);

            overlay = new DummyOverlayRenderer(capi);
            capi.Event.RegisterRenderer(overlay, EnumRenderStage.Ortho, "matestmenu-dummy");

            SoundTest = new SoundTestClient(capi, this);
            channel.SetMessageHandler<TestMenuReplyPacket>(OnReply);
            channel.SetMessageHandler<TestMenuOpenPacket>(_ => dialog?.TryOpen());
            channel.SetMessageHandler<DummyHitPacket>(p => overlay?.OnHit(p));

            capi.Event.LeaveWorld += OnLeaveWorld;
        }

        public void Send(int op, string code = null, int a = 0, int b = 0, int c = 0)
        {
            if (disposed) return;
            channel.SendPacket(new TestMenuActionPacket { Op = op, Code = code, A = a, B = b, C = c });
        }

        private void OnReply(TestMenuReplyPacket p)
        {
            if (SoundTest != null && SoundTest.OnReply(p)) { dialog?.OnReply(p, false); return; }   // a running sound test shows the feedback line itself
            if (dialog != null && dialog.IsOpened())
            {
                dialog.OnReply(p);
            }
            else
            {
                dialog?.OnReply(p); // keeps the toggle mirror current
                if (!string.IsNullOrEmpty(p.Message)) capi.ShowChatMessage(p.Message);
            }
        }

        private void OnLeaveWorld()
        {
            if (dialog != null && dialog.IsOpened()) dialog.TryClose();
            overlay?.Clear();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            capi.Event.LeaveWorld -= OnLeaveWorld;
            SoundTest?.Dispose();
            SoundTest = null;
            if (overlay != null)
            {
                capi.Event.UnregisterRenderer(overlay, EnumRenderStage.Ortho);
                overlay.Dispose();
                overlay = null;
            }
            if (dialog != null)
            {
                if (dialog.IsOpened()) dialog.TryClose();
                dialog.Dispose();
                dialog = null;
            }
        }
    }
}
