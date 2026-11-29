using Lightsaber.Game;
using Lightsaber.Network;
using UnityEngine;
using Zenject;

namespace Lightsaber.Cheats
{
	// Живёт только в сцене TestLightsaber (docs/features/7_SaberFeedback.md) — сводит клинок
	// (SaberView) и фидбек (SaberFeedbackPlayer) напрямую, без сети и без Mirror: в бою это делают
	// SaberPlayerNetwork (на телефоне) и OnStartServer в SaberPlayerNetwork (на хосте).
	// Источник вращения зависит от роли: на телефоне — настоящий гироскоп, на хосте/в редакторе
	// гироскопа нет — симулируем мышью: каждая кнопка крутит ровно одну ось (ЛКМ — кивок, ПКМ —
	// завал, СКМ — кручение), чтобы можно было погонять оси по отдельности, не мешая друг другу.
	public class TestLightsaberBootstrap : MonoBehaviour
	{
		private const int MOUSE_BUTTON_COUNT = 3;

		// Input.GetAxis("Mouse X") — не сырой пиксельный сдвиг, а уже сглаженное самим Unity
		// значение с чувствительностью из Input Manager (там по умолчанию 0.1) — с ним поворот
		// ощущался заметно медленнее реального взмаха телефоном. Поэтому берём сырой сдвиг
		// Input.mousePosition между кадрами напрямую — он не зависит от настроек Input Manager.
		private const float MOUSE_DEG_PER_PIXEL = 1.5f;
		private const float MAX_PITCH_DEG = 80f;

		[SerializeField] private SaberView _saberView;
		[SerializeField] private SaberFeedbackPlayer _feedbackPlayer;

		[Inject] private readonly INetworkRoleManagerReadOnly _networkRoleManager;

		private float _mousePitchDeg;
		private float _mouseRollDeg;
		private float _mouseYawDeg;
		private Vector3 _lastMousePosition;
		private bool _wasArmed = true;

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
			}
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
			LogArmedTransition();
		}

		// Временная диагностика (не для боевого пути — живёт только в TestLightsaber): лог только
		// на смену armed-статуса (не спамим каждый кадр), с позой клинка в этот момент — проверяем
		// версию "вжух зависит от положения клинка" из обсуждения в чате: если дело в позе, она
		// будет похожей раз за разом в момент срабатывания; если нет — будет разной.
		private void LogArmedTransition()
		{
			bool isArmed = _feedbackPlayer.CanTriggerSwing;
			if (isArmed == _wasArmed)
				return;

			Debug.Log($"[TestLightsaberBootstrap] armed: {_wasArmed} -> {isArmed}, " +
				$"сглаженная скорость={_feedbackPlayer.SmoothedSwingSpeedDegPerSec:F0}°/с, " +
				$"поза клинка={_saberView.LastProcessedRotation.eulerAngles}");
			_wasArmed = isArmed;
		}

		// SaberRotationProcessor ждёт "сырой" (ещё не сконвертированный в Unity) attitude — ровно
		// такой же формат отдаёт Input.gyro.attitude на телефоне. ConvertToUnity внутри процессора
		// меняет знак z/w; эта замена сама себе обратна, поэтому чтобы получить "сырой" attitude из
		// желаемого поворота в Unity-осях (кивок/завал/кручение), достаточно применить ту же замену
		// знака ещё раз.
		//
		// Каждая кнопка мыши крутит ровно одну ось — так проще гонять оси по отдельности и видеть,
		// какая из них влияет на звук/картинку, не путая их вместе (как было при одной кнопке на
		// обе оси сразу).
		private (Quaternion rawAttitude, Vector3 rotationRate) ReadMouseInput()
		{
			for (int button = 0; button < MOUSE_BUTTON_COUNT; button++)
			{
				if (Input.GetMouseButtonDown(button))
				{
					_lastMousePosition = Input.mousePosition;
				}
			}

			float pitchDeltaDeg = 0f;
			float rollDeltaDeg = 0f;
			float yawDeltaDeg = 0f;

			bool anyButtonHeld = Input.GetMouseButton(0) || Input.GetMouseButton(1) || Input.GetMouseButton(2);
			if (anyButtonHeld)
			{
				float deltaDeg = -(Input.mousePosition - _lastMousePosition).y * MOUSE_DEG_PER_PIXEL;

				if (Input.GetMouseButton(0))
				{
					pitchDeltaDeg = deltaDeg;
					_mousePitchDeg = Mathf.Clamp(_mousePitchDeg + pitchDeltaDeg, -MAX_PITCH_DEG, MAX_PITCH_DEG);
				}

				if (Input.GetMouseButton(1))
				{
					rollDeltaDeg = deltaDeg;
					_mouseRollDeg += rollDeltaDeg;
				}

				if (Input.GetMouseButton(2))
				{
					yawDeltaDeg = deltaDeg;
					_mouseYawDeg += yawDeltaDeg;
				}

				_lastMousePosition = Input.mousePosition;
			}

			Quaternion unitySpace = Quaternion.Euler(_mousePitchDeg, _mouseYawDeg, _mouseRollDeg);
			Quaternion rawAttitude = new Quaternion(unitySpace.x, unitySpace.y, -unitySpace.z, -unitySpace.w);

			// Скорость считаем прямо из сдвига мыши за кадр, а не через угол между соседними
			// attitude (Quaternion.Inverse(prev)*current + ToAngleAxis): на почти единичных
			// поворотах такой пересчёт шумит — на высоком fps и дробном пиксельном дребезге мыши
			// давал то 0, то десятки тысяч °/с, из-за чего вжух срабатывал почти у самого порога
			// и был еле слышен. Прямой счёт по пройденным градусам/времени такого шума не даёт.
			Vector3 angleDeltaDeg = new Vector3(pitchDeltaDeg, yawDeltaDeg, rollDeltaDeg);
			float speedDegPerSec = Time.deltaTime > 0f ? angleDeltaDeg.magnitude / Time.deltaTime : 0f;
			Vector3 rotationRate = speedDegPerSec > 0f
				? angleDeltaDeg.normalized * (speedDegPerSec * Mathf.Deg2Rad)
				: Vector3.zero;

			return (rawAttitude, rotationRate);
		}
	}
}
