using UnityEngine.SceneManagement;

namespace FfhfGame.Core
{
    /// <summary>Nama adegan dan perpindahan adegan (satu tempat, tanpa string liar).</summary>
    public static class SceneRouter
    {
        public const string Boot = "00_Boot";
        public const string Menu = "01_Menu";
        public const string Tutorial = "02_Tutorial";
        public const string Level01 = "10_Level01";

        public static void Load(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName)) return;
            UnityEngine.Time.timeScale = 1f;
            SceneManager.LoadScene(sceneName, LoadSceneMode.Single);
        }

        public static void LoadBoot() => Load(Boot);
        public static void LoadMenu() => Load(Menu);
        public static void LoadTutorial() => Load(Tutorial);
        public static void LoadLevel() => Load(Level01);
    }
}
