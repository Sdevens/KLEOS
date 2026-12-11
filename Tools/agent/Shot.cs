using System.IO;
using UnityEngine;
public static class Shot
{
    public static string Screen(string path) { ScreenCapture.CaptureScreenshot(path); return path; }
}
