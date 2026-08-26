using System;
using System.Collections;
using System.IO;
using Unity.Netcode;
using UnityEngine;

public class NetworkLauncher : MonoBehaviour
{
    private GUIStyle titleStyle;
    private GUIStyle statusStyle;
    private float quitTime;
    private bool screenshotTaken;

    private void Start()
    {
        CommandLineMode.Read();
        quitTime = float.PositiveInfinity;

        if (!string.IsNullOrEmpty(CommandLineMode.ScreenshotPath))
            StartCoroutine(CaptureTestScreenshot());

        if (CommandLineMode.StartHost)
            NetworkManager.Singleton.StartHost();
        else if (CommandLineMode.StartClient)
            NetworkManager.Singleton.StartClient();
    }

    private void Update()
    {
        if (CommandLineMode.AutoPlay && screenshotTaken && Time.time >= quitTime)
            Application.Quit();
    }

    private IEnumerator CaptureTestScreenshot()
    {
        yield return new WaitForSeconds(7f);
        yield return new WaitForEndOfFrame();

        string folder = Path.GetDirectoryName(CommandLineMode.ScreenshotPath);
        if (!string.IsNullOrEmpty(folder))
            Directory.CreateDirectory(folder);

        const int width = 960;
        const int height = 540;
        Camera camera = Camera.main;
        RenderTexture renderTexture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
        RenderTexture oldTarget = camera.targetTexture;
        RenderTexture oldActive = RenderTexture.active;
        camera.targetTexture = renderTexture;
        camera.Render();
        RenderTexture.active = renderTexture;

        Texture2D image = new Texture2D(width, height, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
        image.Apply();
        File.WriteAllBytes(CommandLineMode.ScreenshotPath, image.EncodeToPNG());

        camera.targetTexture = oldTarget;
        RenderTexture.active = oldActive;
        renderTexture.Release();
        Destroy(renderTexture);
        Destroy(image);

        screenshotTaken = true;
        quitTime = Time.time + 1f;
        Debug.Log("TEST_SCREENSHOT=" + CommandLineMode.ScreenshotPath);
    }

    private void OnGUI()
    {
        titleStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 28, fontStyle = FontStyle.Bold };
        statusStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 17 };

        GUI.Box(new Rect(14f, 14f, 390f, NetworkManager.Singleton.IsListening ? 128f : 210f), string.Empty);
        GUI.Label(new Rect(30f, 25f, 350f, 42f), "NETWORK ARENA", titleStyle);

        if (!NetworkManager.Singleton.IsListening)
        {
            if (GUI.Button(new Rect(30f, 78f, 170f, 45f), "START HOST"))
                NetworkManager.Singleton.StartHost();
            if (GUI.Button(new Rect(215f, 78f, 170f, 45f), "START CLIENT"))
                NetworkManager.Singleton.StartClient();
            GUI.Label(new Rect(30f, 138f, 340f, 55f), "Open the project twice: start Host in one window, then Client in the other.", statusStyle);
        }
        else
        {
            string role = NetworkManager.Singleton.IsHost ? "HOST" : "CLIENT";
            GUI.Label(new Rect(30f, 72f, 340f, 30f), $"Connected as {role}", statusStyle);
            GUI.Label(new Rect(30f, 102f, 350f, 28f), "WASD = Move    SPACE = Shoot", statusStyle);
        }
    }
}

public static class CommandLineMode
{
    public static bool StartHost { get; private set; }
    public static bool StartClient { get; private set; }
    public static bool AutoPlay { get; private set; }
    public static string ScreenshotPath { get; private set; }

    public static void Read()
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i].Equals("-host", StringComparison.OrdinalIgnoreCase)) StartHost = true;
            if (args[i].Equals("-client", StringComparison.OrdinalIgnoreCase)) StartClient = true;
            if (args[i].Equals("-autoplay", StringComparison.OrdinalIgnoreCase)) AutoPlay = true;
            if (args[i].Equals("-screenshot", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                ScreenshotPath = args[++i];
        }
    }
}
