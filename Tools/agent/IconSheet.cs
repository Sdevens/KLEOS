using System.IO;
using System.Linq;
using UnityEngine;
public static class IconSheet
{
    public static string Make(string folder, string outPath)
    {
        var files = Directory.GetFiles(folder, "*.png").Where(f => !Path.GetFileName(f).StartsWith("Sigil")).OrderBy(f => f).ToArray();
        int S = 160, cols = 6, rows = (files.Length + cols - 1) / cols;
        var sheet = new Texture2D(S * cols, S * rows, TextureFormat.RGB24, false);
        var bg = new Color[S * cols * S * rows]; for (int i = 0; i < bg.Length; i++) bg[i] = new Color(0.35f, 0.35f, 0.4f);
        sheet.SetPixels(bg);
        string names = "";
        for (int i = 0; i < files.Length; i++)
        {
            var t = new Texture2D(2, 2); t.LoadImage(File.ReadAllBytes(files[i]));
            var rt = RenderTexture.GetTemporary(S, S); Graphics.Blit(t, rt); RenderTexture.active = rt;
            var small = new Texture2D(S, S, TextureFormat.RGBA32, false); small.ReadPixels(new Rect(0, 0, S, S), 0, 0);
            RenderTexture.active = null; RenderTexture.ReleaseTemporary(rt);
            var px = small.GetPixels(); int x0 = (i % cols) * S, y0 = (rows - 1 - i / cols) * S;
            for (int y = 0; y < S; y++) for (int x = 0; x < S; x++) { var c = px[y * S + x]; var b = sheet.GetPixel(x0 + x, y0 + y); sheet.SetPixel(x0 + x, y0 + y, Color.Lerp(b, c, c.a)); }
            names += i + ":" + Path.GetFileNameWithoutExtension(files[i]) + " ";
        }
        File.WriteAllBytes(outPath, sheet.EncodeToPNG());
        return names;
    }
}
