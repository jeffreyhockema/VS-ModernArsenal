using System;
using System.Reflection;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace ModernArsenal.Tests
{
    /// <summary>review-2026-12: where the vanilla game assets are: VS_ASSETS, else the VintageStoryPath the project was built with.</summary>
    internal static class GamePaths
    {
        public static readonly string VsAssets = Environment.GetEnvironmentVariable("VS_ASSETS") ?? System.IO.Path.Combine(
            System.Linq.Enumerable.FirstOrDefault(System.Linq.Enumerable.OfType<AssemblyMetadataAttribute>(typeof(GamePaths).Assembly.GetCustomAttributes()), a => a.Key == "VintageStoryPath")?.Value ?? @"G:\Games\Vintagestory", "assets");
    }

    /// <summary>Builds Item/ItemStack objects from JSON attributes without a running game.</summary>
    internal static class Make
    {
        private static int nextId = 1;

        public static Item ItemOf(string code, string attributesJson, int durability = 0)
        {
            return new Item
            {
                Code = new AssetLocation("modernarsenal", code),
                ItemId = nextId++,
                Attributes = new JsonObject(JToken.Parse(attributesJson)),
                Durability = durability,
            };
        }

        public static ItemStack Gun(string id, string firearmJson, int durability = 0)
            => new ItemStack(ItemOf("gun-" + id, "{\"firearm\":" + firearmJson + "}", durability));

        public static ItemStack Attachment(string id, string attachmentJson)
            => new ItemStack(ItemOf("attachment-" + id, "{\"attachment\":" + attachmentJson + "}"));
    }

    /// <summary>Interface stand-in (IWorldAccessor): every member returns the default value; enough for code paths that only pass the world along.</summary>
    public class NullProxy : DispatchProxy
    {
        protected override object Invoke(MethodInfo targetMethod, object[] args)
        {
            Type r = targetMethod.ReturnType;
            return r.IsValueType && r != typeof(void) ? Activator.CreateInstance(r) : null;
        }

        public static T Create<T>() where T : class => DispatchProxy.Create<T, NullProxy>();
    }
}
