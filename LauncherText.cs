namespace LarpLauncher
{
    internal static class LauncherText
    {
#if CHINESE
        public const string RuntimeLanguage = "zh-CN";
        public const string FontFamily = "Microsoft YaHei UI";
#else
        public const string RuntimeLanguage = "en";
        public const string FontFamily = "Segoe UI";
#endif

        public static string Get(string english, string chinese)
        {
#if CHINESE
            return chinese;
#else
            return english;
#endif
        }
    }
}
