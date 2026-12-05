using Mirror;
using UnityEngine;
using Lightsaber.Game;
using Zenject;

namespace Lightsaber.Network
{
	// Транспорт игрока меча: только приём сырых данных гироскопа с телефона.
	// Вся математика (оси, хват, калибровка, сглаживание) живёт в Lightsaber.Game — здесь её нет.
	public class SaberPlayerNetwork : NetworkBehaviour
	{
		public int PlayerIndex { get; private set; }
		public Quaternion RawAttitude { get; private set; } = Quaternion.identity;
		public Vector3 RawRotationRate { get; private set; }
		public Vector3 RawUserAcceleration { get; private set; }

		[Inject] private DiContainer _container;

		[SerializeField] private GameObject _phoneModelPrefab;
		[SerializeField] private float _sendRateHz = 60f;

		private float _sendInterval;
		private float _timeSinceLastSend;
		private SaberView _saberView;

		private void Awake()
		{
			_sendInterval = 1f / Mathf.Max(_sendRateHz, 1f);
		}

		// Выполняется один раз и только на серверной копии объекта (на хосте).
		// Модель меча нужна только там — показывать её на экране телефона смысла нет.
		public override void OnStartServer()
		{
			base.OnStartServer();

			if (_phoneModelPrefab == null)
				return;

			GameObject modelInstance = Instantiate(_phoneModelPrefab, transform.position, transform.rotation);

			// Без этой строки [Inject]-поля SaberView на этой модельке останутся пустыми —
			// объект создан обычным Instantiate, Zenject о нём ничего не знает.
			_container.InjectGameObject(modelInstance);

			if (modelInstance.TryGetComponent(out _saberView))
			{
				_saberView.SetFeedbackReceiver(GetComponent<SaberFeedbackNetwork>());
				_saberView.Register();
			}
		}

		public override void OnStartLocalPlayer()
		{
			base.OnStartLocalPlayer();
			Input.gyro.enabled = true;
			AndroidVolumeKeyBridge.KeyPressed += HandleVolumeKeyPressed;

			// Кнопки громкости перехвачены (AndroidVolumeKeyBridge) и больше не меняют громкость
			// сами — фиксируем её один раз здесь, иначе телефон останется на том уровне, что был
			// до запуска игры (хоть 0, хоть максимум).
			AndroidVolume.Apply();
		}

		public override void OnStopLocalPlayer()
		{
			base.OnStopLocalPlayer();
			AndroidVolumeKeyBridge.KeyPressed -= HandleVolumeKeyPressed;
		}

		private void Update()
		{
			if (!isLocalPlayer)
				return;

			_timeSinceLastSend += Time.deltaTime;
			if (_timeSinceLastSend < _sendInterval)
				return;

			_timeSinceLastSend = 0f;

			Gyroscope gyro = Input.gyro;
			CmdSendRawData(gyro.attitude, gyro.rotationRate, gyro.userAcceleration);
		}

		// Вызывает CustomNetworkManager сразу после спавна, один раз.
		public void ServerSetIndex(int index)
		{
			PlayerIndex = index;
		}

		// Зовёт кнопка выхода на телефоне. Сцену может сменить только сервер,
		// поэтому просьба уходит на хост через Command.
		public void RequestReturnToLobby(string lobbySceneName)
		{
			if (isLocalPlayer)
			{
				CmdRequestReturnToLobby(lobbySceneName);
			}
		}

		private void HandleVolumeKeyPressed(VolumeKeyDirection direction)
		{
			CmdVolumeButtonPressed(direction);
		}

		// Канал Unreliable: пакет может потеряться без ретрансляции — это ок,
		// следующий придёт через 1/sendRateHz секунды, ждать подтверждения смысла нет.
		[Command(channel = Channels.Unreliable)]
		private void CmdSendRawData(Quaternion attitude, Vector3 rotationRate, Vector3 userAcceleration)
		{
			RawAttitude = attitude;
			RawRotationRate = rotationRate;
			RawUserAcceleration = userAcceleration;

			_saberView?.ApplyRawAttitude(attitude, rotationRate);
		}

		[Command]
		private void CmdRequestReturnToLobby(string lobbySceneName)
		{
			NetworkManager.singleton.ServerChangeScene(lobbySceneName);
		}

		// Кнопка громкости с телефона (AndroidVolumeKeyBridge) — обе (вверх/вниз) делают одно и то
		// же: вкл/выкл клинка. Направление пока только логируем — различать их (например, для
		// зажатия) оставили на будущее, см. docs/IDEAS.md.
		[Command]
		private void CmdVolumeButtonPressed(VolumeKeyDirection direction)
		{
			Debug.Log($"[SaberPlayerNetwork] Кнопка громкости: {direction}");
			_saberView?.ToggleIgnition();
		}
	}
}
