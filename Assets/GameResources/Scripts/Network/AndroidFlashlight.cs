using UnityEngine;

namespace Lightsaber.Network
{
	// Фонарик телефона через Camera2 (CameraManager.setTorchMode) — не открывает камеру, поэтому
	// не конфликтует с остальной игрой и (по докам Android 13+) не требует разрешения камеры.
	// На более старых версиях поведение не проверено на реальном устройстве — любое исключение
	// просто выключает фичу (_isUnavailable), игра из-за фонарика не падает.
	public static class AndroidFlashlight
	{
		private static AndroidJavaObject _cameraManager;
		private static string _torchCameraId;
		private static bool _isUnavailable;

		public static void SetTorch(bool isOn)
		{
#if UNITY_ANDROID && !UNITY_EDITOR
			if (_isUnavailable || !TryGetTorchCamera())
			{
				_isUnavailable = true;
				return;
			}

			try
			{
				_cameraManager.Call("setTorchMode", _torchCameraId, isOn);
			}
			catch (AndroidJavaException exception)
			{
				Debug.LogWarning($"[AndroidFlashlight] Не удалось переключить фонарик: {exception.Message}");
				_isUnavailable = true;
			}
#endif
		}

#if UNITY_ANDROID && !UNITY_EDITOR
		private static bool TryGetTorchCamera()
		{
			if (_cameraManager != null && _torchCameraId != null)
				return true;

			try
			{
				using AndroidJavaClass unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
				using AndroidJavaObject activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
				_cameraManager = activity.Call<AndroidJavaObject>("getSystemService", "camera");

				using AndroidJavaClass characteristicsClass = new AndroidJavaClass("android.hardware.camera2.CameraCharacteristics");
				using AndroidJavaObject flashAvailableKey = characteristicsClass.GetStatic<AndroidJavaObject>("FLASH_INFO_AVAILABLE");

				foreach (string cameraId in _cameraManager.Call<string[]>("getCameraIdList"))
				{
					using AndroidJavaObject characteristics =
						_cameraManager.Call<AndroidJavaObject>("getCameraCharacteristics", cameraId);

					// CameraCharacteristics.get(Key<T>) — generic-метод, в байткоде стёрт до Object:
					// Call<bool> напрямую не находит метод по сигнатуре (ищет Z, а в classfile
					// Ljava/lang/Object;). Берём Object (боксированный Boolean) и распаковываем сами.
					using AndroidJavaObject hasFlashValue = characteristics.Call<AndroidJavaObject>("get", flashAvailableKey);

					if (hasFlashValue != null && hasFlashValue.Call<bool>("booleanValue"))
					{
						_torchCameraId = cameraId;
						return true;
					}
				}
			}
			catch (AndroidJavaException exception)
			{
				Debug.LogWarning($"[AndroidFlashlight] Не удалось найти камеру с фонариком: {exception.Message}");
			}

			return false;
		}
#endif
	}
}
