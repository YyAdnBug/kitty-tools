// 出错时给用户看的那半句（Core/ErrorText，PLAN-v69 §3.11）：认得出的说人话，认不出的给一句笼统的，类型名和系统原文都不露。
using System.ComponentModel;
using KittyTools.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace KittyTools.Tests;

[TestClass]
public sealed class ErrorTextTests
{
    [TestMethod]
    public void SaysWhyInPlainWords()
    {
        Assert.AreEqual("它正被别的程序占着", ErrorText.For(new IOException("The process cannot access the file", unchecked((int)0x80070020))));
        Assert.AreEqual("磁盘空间不够了", ErrorText.For(new IOException("There is not enough space", unchecked((int)0x80070070))));
        Assert.AreEqual("没有权限读写这个位置", ErrorText.For(new UnauthorizedAccessException()));
        Assert.AreEqual("没有权限读写这个位置", ErrorText.For(new Win32Exception(5)));
        Assert.AreEqual("找不到它了，可能删掉或者改了名", ErrorText.For(new FileNotFoundException()));
        Assert.AreEqual("内存不够了", ErrorText.For(new OutOfMemoryException()));
        // 套着的：外面那层认不出就看里面
        Assert.AreEqual("等太久了，没有回应", ErrorText.For(new InvalidOperationException("wrapper", new TimeoutException())));
    }

    [TestMethod]
    public void UnknownErrorsDoNotLeakTheSystemText()
        => Assert.AreEqual("没查出原因，可以过一会儿再试", ErrorText.For(new InvalidOperationException(@"C:\Users\someone\secret.txt")));
}
