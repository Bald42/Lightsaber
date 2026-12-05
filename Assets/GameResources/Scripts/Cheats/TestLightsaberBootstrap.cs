using Lightsaber.Game;
using Lightsaber.Network;
using UnityEngine;
using Zenject;

namespace Lightsaber.Cheats
{
	// Живёт только в сцене TestLightsaber (docs/features/7_SaberFeedback.md) — сводит клинок
	// (SaberView) и фидбек (SaberFeedbackPlayer) напрямую, без сети и без Mirror: в бою это делают
	// SaberPlayerNetwork (на телефоне) и OnStartServer в SaberPlayerNetwork (на хосте).
	// Источник вращения зависит от роли: на телефоне — настоящий гироскоп (тот же поворот, что в бою,
	// только без хоста), на хосте/в редакторе гироскопа нет — симулируем мышью: каждая кнопка крутит
	// ровно одну ось самого телефона (ЛКМ — короткая сторона, ПКМ — сквозь экран, СКМ — длинная
	// сторона, она же ось клинка), как крутил бы настоящий телефон. Старт симуляции — поза 3
	// (боевая нейтраль: клинок вертикально, экран вбок).
	public class TestLightsaberBootstrap : MonoBehaviour
	{
		private const int MOUSE_BUTTON_COUNT = 3;

		// Input.GetAxis("Mouse X") — не сырой пиксельный сдвиг, а уже сглаженное самим Unity
		// значение с чувствительностью из Input Manager (там по умолчанию 0.1) — с ним поворот
		// ощущался заметно медленнее реального взмаха телефоном. Поэтому берём сырой сдвиг
		// Input.mousePosition между кадрами напрямую — он не зависит от настроек Input Manager.
		private const float MOUSE_DEG_PER_PIXEL = 1.5f;

		// Поворот в "Unity-осях" (см. ToRawAttitude). Поза 1 — телефон на столе экраном вверх,
		// динамиком к монитору: клинок горизонтально. Поза 3 — боевая нейтраль: клинок вертикально,
		// экран смотрит вбок (вправо от камеры). Числа подобраны прогоном через SaberRotationProcessor.
		private static readonly Quaternion POSE_1_ATTITUDE = Quaternion.identity;
		private static readonly Quaternion POSE_3_ATTITUDE = Quaternion.Euler(0f, 0f, 90f) * Quaternion.Euler(-90f, 0f, 0f);

		[SerializeField] private SaberView _saberView;
		[SerializeField] private SaberFeedbackPlayer _feedbackPlayer;

		[Inject] private readonly INetworkRoleManagerReadOnly _networkRoleManager;

		private Quaternion _mouseAttitude = POSE_3_ATTITUDE;
		private Vector3 _lastMousePosition;

		private void Start()
		{
			_saberView.SetFeedbackReceiver(_feedbackPlayer);
			_saberView.Register();
			// В бою это включает SaberFeedbackNetwork.OnStartLocalPlayer() — здесь сети нет,
			// включаем сами сразу (см. комментарий у SaberFeedbackPlayer.IsActive).
			_feedbackPlayer.IsActive = true;

			if (_networkRoleManager.CurrentRole == NetworkRole.Client)
			{
				Input.gyro.enabled = true;
				return;
			}

			// Калибровка работает только в позе 1 (клинок горизонтален), автокалибровка SaberView
			// в позе 3 промахнулась бы. Поэтому калибруем сами по позе 1 и сразу переходим в позу 3.
			_saberView.ApplyRawAttitude(ToRawAttitude(POSE_1_ATTITUDE), Vector3.zero);
			_saberView.Calibrate();
			_mouseAttitude = POSE_3_ATTITUDE;
		}

		private void Update()
		{
			Quaternion rawAttitude;
			Vector3 rotationRate;

			if (_networkRoleManager.CurrentRole == NetworkRole.Client)
			{
				rawAttitude = Input.gyro.attitude;
				rotationRate = Input.gyro.rotationRate;
				_feedbackPlayer.RotationRateOverride = null;
			}
			else
			{
				(rawAttitude, rotationRate) = ReadMouseInput();
				_feedbackPlayer.RotationRateOverride = rotationRate;
			}

			_saberView.ApplyRawAttitude(rawAttitude, rotationRate);
		}

		// SaberRotationProcessor ждёт "сырой" (ещё не сконвертированный в Unity) attitude — ровно
		// такой же формат отдаёт Input.gyro.attitude на телефоне. ConvertToUnity внутри процессора
		// меняет знак z/w; эта замена сама себе обратна, поэтому чтобы получить "сырой" attitude из
		// желаемого поворота в Unity-осях, достаточно применить ту же замену знака ещё раз.
		private static Quaternion ToRawAttitude(Quaternion unityAttitude)
		{
			return new Quaternion(unityAttitude.x, unityAttitude.y, -unityAttitude.z, -unityAttitude.w);
		}

		// Каждая кнопка мыши крутит ровно одну ось телефона: так проще гонять оси по отдельности
		// и видеть, какая из них влияет на звук/картинку. Дельта поворота умножается справа — это
		// поворот в осях самого телефона, как и у настоящего гироскопа (rotationRate тоже в осях
		// телефона). Поэтому в позе 3 ЛКМ наклоняет клинок вбок, ПКМ — к камере, СКМ крутит вокруг
		// клинка — так же, как повёл бы себя настоящий телефон в этой позе.
		private (Quaternion rawAttitude, Vector3 rotationRate) ReadMouseInput()
		{
			for (int button = 0; button < MOUSE_BUTTON_COUNT; button++)
			{
				if (Input.GetMouseButtonDown(button))
				{
					_lastMousePosition = Input.mousePosition;
				}
			}

			Vector3 angleDeltaDeg = Vector3.zero;

			bool anyButtonHeld = Input.GetMouseButton(0) || Input.GetMouseButton(1) || Input.GetMouseButton(2);
			if (anyButtonHeld)
			{
				float deltaDeg = -(Input.mousePosition - _lastMousePosition).y * MOUSE_DEG_PER_PIXEL;

				if (Input.GetMouseButton(0))
				{
					angleDeltaDeg.x = deltaDeg;
				}

				if (Input.GetMouseButton(1))
				{
					angleDeltaDeg.z = deltaDeg;
				}

				if (Input.GetMouseButton(2))
				{
					angleDeltaDeg.y = deltaDeg;
				}

				_lastMousePosition = Input.mousePosition;
			}

			_mouseAttitude = (_mouseAttitude * Quaternion.Euler(angleDeltaDeg)).normalized;

			// Скорость считаем прямо из сдвига мыши за кадр, а не через угол между соседними
			// attitude (Quaternion.Inverse(prev)*current + ToAngleAxis): на почти единичных
			// поворотах такой пересчёт шумит — на высоком fps и дробном пиксельном дребезге мыши
			// давал то 0, то десятки тысяч °/с, из-за чего вжух срабатывал почти у самого порога
			// и был еле слышен. Прямой счёт по пройденным градусам/времени такого шума не даёт.
			float speedDegPerSec = Time.deltaTime > 0f ? angleDeltaDeg.magnitude / Time.deltaTime : 0f;
			Vector3 rotationRate = speedDegPerSec > 0f
				? angleDeltaDeg.normalized * (speedDegPerSec * Mathf.Deg2Rad)
				: Vector3.zero;

			return (ToRawAttitude(_mouseAttitude), rotationRate);
		}
	}
}
