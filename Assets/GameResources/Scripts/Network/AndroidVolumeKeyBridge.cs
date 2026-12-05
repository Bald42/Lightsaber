using System;
using UnityEngine;

namespace Lightsaber.Network
{
	public enum VolumeKeyDirection
	{
		Up,
		Down,
	}

	// Мост Android → Unity для кнопок громкости. Нативная часть — VolumeKeyActivity
	// (Assets/Plugins/Android), она глушит системную реакцию (слайдер, звук) и зовёт сюда через
	// UnitySendMessage по точному имени этого GameObject'а — поэтому мост не статический, как
	// AndroidFlashlight: UnitySendMessage умеет звать только метод экземпляра на объекте сцены,
	// статику так не дёрнуть.
	// Живёт в Init, переживает смену сцен (singleton-паттерн как у PersistentEventSystem) —
	// нажатие могло случиться раньше, чем успеет заспавниться сетевой игрок.
	public class AndroidVolumeKeyBridge : MonoBehaviour
	{
		public static event Action<VolumeKeyDirection> KeyPressed;

		private static AndroidVolumeKeyBridge _instance;

		private void Awake()
		{
			if (_instance != null)
			{
				Destroy(gameObject);
				return;
			}

			_instance = this;
			DontDestroyOnLoad(gameObject);
		}

		// Вызывается нативным VolumeKeyActivity.dispatchKeyEvent через UnitySendMessage.
		// Имя метода и значения "up"/"down" захардкожены на обеих сторонах — поменять
		// в одном месте без другого нельзя.
		public void OnVolumeKeyPressed(string direction)
		{
			Debug.Log($"[AndroidVolumeKeyBridge] Кнопка громкости (локально на телефоне): {direction}");

			switch (direction)
			{
				case "up":
					KeyPressed?.Invoke(VolumeKeyDirection.Up);
					break;
				case "down":
					KeyPressed?.Invoke(VolumeKeyDirection.Down);
					break;
				default:
					Debug.LogWarning($"[AndroidVolumeKeyBridge] Неизвестное значение от нативного плагина: {direction}");
					break;
			}
		}
	}
}
