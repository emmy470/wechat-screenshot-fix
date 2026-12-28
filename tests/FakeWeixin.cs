using System;
using System.IO;

internal static class FakeWeixin
{
    private static int Main()
    {
        string directory = AppDomain.CurrentDomain.BaseDirectory;
        File.WriteAllText(Path.Combine(directory, "fake-weixin-launched.marker"), "launched");
        return 0;
    }
}
