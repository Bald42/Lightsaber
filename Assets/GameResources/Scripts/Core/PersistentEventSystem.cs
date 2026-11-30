using UnityEngine;

namespace Lightsaber.Core
{
	// Единственный EventSystem на игру — живёт в Init и переживает смену сцен. Раньше свой
	// EventSystem был в каждой сцене (Lobby, GameScene) и умирал при переходе на сцену без
	// него (TestLightsaber) — тогда ни одна uGUI-кнопка (включая SRDebugger) не ловила клики.
	// TestLightsaber по задумке открывается и напрямую (Play сразу на ней, минуя Init) — на этот
	// случай свой экземпляр с этим же скриптом есть и там: если персистентный из Init уже есть,
	// новый сам себя уничтожает (обычный singleton-паттерн), если нет — становится персистентным.
	public class PersistentEventSystem : MonoBehaviour
	{
		private static PersistentEventSystem _instance;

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
	}
}
