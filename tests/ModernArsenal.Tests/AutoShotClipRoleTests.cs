using ModernArsenal.Debug.Client;
using ModernArsenal.Firearms.Client.ViewModel;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>AutoShot StartClip: a shot-list clip name that is a role of the held gun plays the gun's role clip, not a generic clip of the same name.</summary>
    public class AutoShotClipRoleTests
    {
        [Fact]
        public void RoleOfTheGunWinsOverALiteralClipName()
        {
            var g = new VmGunConfig();
            g.Clips["unjam"] = "mp40-unjam";
            g.Clips["cycle"] = null;   // "no clip" is still a role: gameplay plays nothing, the harness must not play a generic "cycle"
            Assert.True(AutoShotRunner.IsRoleOf(g, null, "unjam"));
            Assert.True(AutoShotRunner.IsRoleOf(g, null, "cycle"));
            Assert.False(AutoShotRunner.IsRoleOf(g, null, "mp40-unjam"));   // a literal clip name
            Assert.False(AutoShotRunner.IsRoleOf(g, null, "tommy-drum-empty"));
            Assert.False(AutoShotRunner.IsRoleOf(null, null, "unjam"));
        }

        [Fact]
        public void MagazineAttachmentRolesCount()
        {
            var g = new VmGunConfig();
            g.AttachClips["attachment-drum50"] = new System.Collections.Generic.Dictionary<string, string> { ["reloadEmpty"] = "tommy-drum-empty" };
            Assert.True(AutoShotRunner.IsRoleOf(g, "attachment-drum50", "reloadEmpty"));
            Assert.False(AutoShotRunner.IsRoleOf(g, null, "reloadEmpty"));
            Assert.False(AutoShotRunner.IsRoleOf(g, "attachment-other", "reloadEmpty"));
        }
    }
}
