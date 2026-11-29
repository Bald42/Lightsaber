using UnityEngine;

namespace Lightsaber.Network
{
	// Чит-настройки фидбека на телефоне (FeedbackCheatTab) — PlayerPrefs, чтобы жило между
	// запусками без своей системы сохранений.
	// TODO: переделать правильно на нормальные сейвы и настройки.
	public static class SaberFeedbackPrefs
	{
		private const string VIBRATION_KEY = "SaberFeedback_Vibration";
		private const string FLASH_KEY = "SaberFeedback_Flash";
		private const string SOUND_KEY = "SaberFeedback_Sound";

		public static bool IsVibrationEnabled
		{
			get => PlayerPrefs.GetInt(VIBRATION_KEY, 1) == 1;
			set => PlayerPrefs.SetInt(VIBRATION_KEY, value ? 1 : 0);
		}

		public static bool IsFlashEnabled
		{
			get => PlayerPrefs.GetInt(FLASH_KEY, 1) == 1;
			set => PlayerPrefs.SetInt(FLASH_KEY, value ? 1 : 0);
		}

		// Звук пока нигде не проигрывается — задел под SaberFeedbackNetwork, когда он появится.
		public static bool IsSoundEnabled
		{
			get => PlayerPrefs.GetInt(SOUND_KEY, 1) == 1;
			set => PlayerPrefs.SetInt(SOUND_KEY, value ? 1 : 0);
		}
	}
}
