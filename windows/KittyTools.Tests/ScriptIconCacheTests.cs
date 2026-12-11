// 脚本网址图标的缓存名和图片判断（PLAN-v41 复查 MD:76，mac ScriptIcons.cacheName / isImage）。
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class ScriptIconCacheTests
{
    [TestMethod]
    public void CacheNameIsTheUrlHash()
    {
        Assert.AreEqual(64, ScriptIconCache.CacheName("https://example.com/a.png").Length);
        Assert.AreEqual(ScriptIconCache.CacheName("https://example.com/a.png"), ScriptIconCache.CacheName("https://example.com/a.png"));
        Assert.AreNotEqual(ScriptIconCache.CacheName("https://example.com/a.png"), ScriptIconCache.CacheName("https://example.com/b.png"));
        Assert.AreEqual(ScriptIconCache.CacheName("x"), ScriptIconCache.CacheName("x").ToLowerInvariant());
    }

    [TestMethod]
    public void OnlyKnownImageHeaders()
    {
        Assert.IsTrue(ScriptIconCache.IsImage(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A }));
        Assert.IsTrue(ScriptIconCache.IsImage(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 }));
        Assert.IsTrue(ScriptIconCache.IsImage("GIF89a"u8));
        Assert.IsTrue(ScriptIconCache.IsImage(new byte[] { 0x00, 0x00, 0x01, 0x00, 0x01 }));
        Assert.IsTrue(ScriptIconCache.IsImage("RIFF\0\0\0\0WEBPVP8 "u8));
        Assert.IsFalse(ScriptIconCache.IsImage("<html><body>"u8), "网页不是图片");
        Assert.IsFalse(ScriptIconCache.IsImage("RIFF\0\0\0\0WAVE"u8));
        Assert.IsFalse(ScriptIconCache.IsImage(ReadOnlySpan<byte>.Empty));
    }
}
