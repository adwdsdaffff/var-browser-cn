using UnityEngine;

namespace var_browser
{
	//界面文本集中在这里，只覆盖插件自己用 IMGUI 画的那一层。
	//FileBrowser 与 Hub 面板的文字来自游戏 prefab 以及 XUnity.AutoTranslator，
	//不走这张表，避免两套翻译互相干扰。
	//约定：这里只放"给人看的字"。凡是参与逻辑比较或持久化的值——
	//tag 原文、fileBrowserSortBy 枚举名、JSONStorable 的 name、配置键——
	//一律不进这张表，否则翻译会把功能翻坏。
	static class UiText
	{
		static bool s_Chinese;

		public static void Init(string setting)
		{
			if (setting == "zh")
			{
				s_Chinese = true;
				return;
			}
			if (setting == "en")
			{
				s_Chinese = false;
				return;
			}
			//auto: 跟随系统语言
			SystemLanguage language = Application.systemLanguage;
			s_Chinese = language == SystemLanguage.Chinese
				|| language == SystemLanguage.ChineseSimplified
				|| language == SystemLanguage.ChineseTraditional;
		}

		public static bool Chinese
		{
			get { return s_Chinese; }
		}

		public static string T(string en, string zh)
		{
			return s_Chinese ? zh : en;
		}
	}
}
