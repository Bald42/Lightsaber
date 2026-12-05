using UnityEngine;

namespace Lightsaber.Network
{
	// Громкость медиа (STREAM_MUSIC) на телефоне через AudioManager — тот же приём, что
	// AndroidFlashlight (Camera2). Нужно, т.к. кнопки громкости теперь перехвачены игрой
	// (VolumeKeyActivity) и больше не долетают до системы — громкость сама не меняется,
	// поэтому фиксируем её в разумное значение сами, один раз при старте локального игрока
	// на телефоне (SaberPlayerNetwork.OnStartLocalPlayer).
	public static class AndroidVolume
	{
		private const int DEFAULT_MEDIA_VOLUME_PERCENT = 50;

		private static int _mediaVolumePercent = DEFAULT_MEDIA_VOLUME_PERCENT;
		private static bool _isUnavailable;

		// Чит (FeedbackCheatTab) меняет это значение живьём — сеттер сразу применяет на устройстве,
		// отдельной кнопки "применить" не нужно. "потом сделаем какие-нить настройки" — пока просто
		// статика, как и остальные живые параметры фидбека (SaberFeedbackPlayer).
		public static int MediaVolumePercent
		{
			get => _mediaVolumePercent;
			set
			{
				_mediaVolumePercent = Mathf.Clamp(value, 0, 100);
				Apply();
			}
		}

		public static void Apply()
		{
#if UNITY_ANDROID && !UNITY_EDITOR
			if (_isUnavailable)
			{
				return;
			}

			try
			{
				using AndroidJavaClass unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
				using AndroidJavaObject activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
				using AndroidJavaObject audioManager = activity.Call<AndroidJavaObject>("getSystemService", "audio");
				using AndroidJavaClass audioManagerClass = new AndroidJavaClass("android.media.AudioManager");

				int streamMusic = audioManagerClass.GetStatic<int>("STREAM_MUSIC");
				int maxVolume = audioManager.Call<int>("getStreamMaxVolume", streamMusic);
				int targetVolume = Mathf.RoundToInt(_mediaVolumePercent / 100f * maxVolume);

				// flags = 0: без системного тоста с полоской громкости — громкость меняет игра,
				// не пользователь, тосту тут не место.
				audioManager.Call("setStreamVolume", streamMusic, targetVolume, 0);
			}
			catch (AndroidJavaException exception)
			{
				Debug.LogWarning($"[AndroidVolume] Не удалось выставить громкость: {exception.Message}");
				_isUnavailable = true;
			}
#endif
		}
	}
}
