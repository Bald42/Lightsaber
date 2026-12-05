using System.Collections;
using UnityEngine;
using Zenject;

namespace Lightsaber.Game
{
	// Телефон и клинок — одна деталь (рукоять + лезвие), крутится целиком по пересчитанному
	// повороту. Живёт на хосте: SaberPlayerNetwork инстанциирует этот объект и сразу после
	// инъекции зовёт Register().
	// Поворот применяется не в момент прихода сетевого пакета (ApplyRawAttitude только
	// запоминает цель), а каждый FixedUpdate через kinematic Rigidbody.MoveRotation со
	// сглаживанием — так дёргания от неравномерных пакетов сети не долетают до картинки.
	[RequireComponent(typeof(Rigidbody))]
	public class SaberView : MonoBehaviour
	{
		public Quaternion LastRawAttitude { get; private set; } = Quaternion.identity;
		public Quaternion LastProcessedRotation { get; private set; } = Quaternion.identity;
		public bool IsFrozen { get; set; }
		public bool IsCalibrated { get; private set; }
		public bool IsIgnited { get; private set; }
		public bool IsPhoneModelVisible { get; private set; }
		public ISaberFeedbackReceiver Feedback { get; private set; }

		// Поза 3 (боевая нейтраль): клинок (Vector3.up рукояти) вертикален, по нему калибровку не
		// сделать (нет горизонтальной составляющей) — берём боковую ось, она горизонтальна.
		// Right давал экран влево вместо вправо (зеркально, знак перепутан) — Left.
		// Как и остальные геометрические константы в этом файле — подбирается вживую на устройстве.
		private static readonly Vector3 POSE_3_CALIBRATION_AXIS = Vector3.left;

		[Inject] private SaberSettings _settings;
		[Inject] private ISaberPlayerRegistry _registry;
		[Inject] private IDroneDuelManager _duelManager;

		// Нужен только ради коллайдера: его выключаем вместе с клинком (ToggleIgnition).
		[SerializeField] private Transform _bladeTransform;

		// Рендереры модели телефона (корпус и экран) — нужны для тестов калибровки. Явный список, а не
		// "все рендереры в детях": иначе вместе с телефоном спрятались бы рукоять и клинок.
		[SerializeField] private Renderer[] phoneModelRenderers;

		// Отдельный родитель над _bladeTransform, сдвинутый в рукоять — скейлим по Y только его,
		// чтобы лезвие выезжало из рукояти, а не росло от середины в обе стороны.
		[SerializeField] private Transform _bladePivotTransform;

		private const float TRANSIENT_HINT_SECONDS = 2f;
		private const float IGNITE_ANIMATION_SECONDS = 0.25f;

		private const string NOT_CALIBRATED_HINT = "Не откалибровано: включи клинок кнопкой громкости " +
			"(или Calibrate в читах)";
		private const string FAILED_HINT = "Калибровка не прошла: выбранная ось почти вертикальна, смени позу";
		private const string SUCCESS_HINT = "Откалибровано";

		private SaberRotationProcessor _processor;
		private Rigidbody _rigidbody;
		private Collider _bladeCollider;
		private Coroutine _igniteCoroutine;
		private GUIStyle _hintStyle;
		private string _transientHint;
		private float _transientHintUntil;

		// Модель телефона по умолчанию спрятана: в игре виден только меч (рукоять и клинок).
		// Включается читом "Show phone model" (SaberCheatTab, только хост).
		// Клинок стартует выключенным (см. IsIgnited) — синхронизируем визуал с этим состоянием сразу,
		// а не ждём первого ToggleIgnition.
		private void Awake()
		{
			SetPhoneModelVisible(false);

			_bladeCollider = _bladeTransform != null ? _bladeTransform.GetComponent<Collider>() : null;
			if (_bladeCollider != null)
			{
				_bladeCollider.enabled = false;
			}

			if (_bladePivotTransform != null)
			{
				Vector3 scale = _bladePivotTransform.localScale;
				scale.y = 0f;
				_bladePivotTransform.localScale = scale;
			}
		}

		private void OnDestroy()
		{
			_registry?.Unregister(this);
		}

		// Поворот живёт здесь, а не в Update: двигаем kinematic Rigidbody через MoveRotation,
		// это должно происходить в шаге физики. Заодно даёт постоянный dt для сглаживания,
		// не зависящий от FPS хоста.
		private void FixedUpdate()
		{
			if (IsFrozen)
			{
				return;
			}

			_rigidbody ??= GetComponent<Rigidbody>();

			float maxDelta = _settings.SmoothingDegreesPerSecond * Time.fixedDeltaTime;
			Quaternion smoothed = Quaternion.RotateTowards(transform.rotation, LastProcessedRotation, maxDelta);
			_rigidbody.MoveRotation(smoothed);
		}

		// Пробел на хосте — дублирует кнопку громкости с телефона (SaberPlayerNetwork.
		// CmdVolumeButtonPressed), для отладки без телефона под рукой. Лежит здесь, а не в
		// SaberPlayerNetwork, т.к. SaberView существует только на хосте (есть физическая
		// клавиатура), а SaberPlayerNetwork — сетевой компонент телефона.
		private void Update()
		{
			if (Input.GetKeyDown(KeyCode.Space))
			{
				ToggleIgnition();
			}
		}

		// Отладочная подсказка на экране хоста: калибровка сбрасывается при каждом старте Play,
		// без надписи легко забыть её сделать. Пока игрок один — у N игроков надписи наложатся.
		private void OnGUI()
		{
			string hint = CurrentHint();
			if (hint == null)
			{
				return;
			}

			_hintStyle ??= new GUIStyle(GUI.skin.label)
			{
				fontSize = 28,
				alignment = TextAnchor.UpperCenter,
				wordWrap = true
			};

			Rect rect = new Rect(120f, 20f, Screen.width - 240f, 160f);

			// Чёрная тень на 2 пикселя — чтобы текст читался и на небе, и на полу.
			_hintStyle.normal.textColor = Color.black;
			GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), hint, _hintStyle);
			_hintStyle.normal.textColor = Color.yellow;
			GUI.Label(rect, hint, _hintStyle);
		}

		// Зовёт SaberPlayerNetwork сразу после Instantiate + InjectGameObject —
		// до этого момента [Inject]-поля ещё не заполнены (Awake уже отработал бы с пустыми).
		public void Register()
		{
			_registry.Register(this);
		}

		public void SetFeedbackReceiver(ISaberFeedbackReceiver feedbackReceiver)
		{
			Feedback = feedbackReceiver;
		}

		// Поза 1: телефон на столе, динамик к монитору, клинок горизонтален. Используется
		// читами/TestLightsaberBootstrap, в боевом включении клинка не участвует (см. CalibrateForPose3).
		public void Calibrate()
		{
			TryCalibrate(Vector3.up);
		}

		// Поза 3 (боевая нейтраль): экран вправо, динамик вверх, кнопки громкости вперёд.
		// Этим калибруемся при включении клинка кнопкой громкости (ToggleIgnition).
		public void CalibrateForPose3()
		{
			TryCalibrate(POSE_3_CALIBRATION_AXIS);
		}

		private void TryCalibrate(Vector3 localAxis)
		{
			_processor ??= new SaberRotationProcessor(_settings);

			if (_processor.Calibrate(LastRawAttitude, localAxis))
			{
				IsCalibrated = true;
				ShowTransientHint(SUCCESS_HINT);
				return;
			}

			ShowTransientHint(FAILED_HINT);
			Debug.LogWarning("[SaberView] Калибровка пропущена: выбранная ось почти вертикальна.");
		}

		public void ResetCalibration()
		{
			_processor?.ResetCalibration();
			IsCalibrated = false;
			_transientHintUntil = 0f;
		}

		public void ApplyRawAttitude(Quaternion rawAttitude, Vector3 rotationRate)
		{
			_processor ??= new SaberRotationProcessor(_settings);

			LastRawAttitude = rawAttitude;
			LastProcessedRotation = _processor.Process(rawAttitude, rotationRate);
		}

		// Прячет визуал "телефонной" части (корпус + ScreenFace); рукоять и клинок остаются видны и
		// крутятся вместе с остальным объектом в любом случае — это чисто про видимость. Коллайдеры
		// не трогаем: по корпусу по-прежнему считаются попадания.
		public void SetPhoneModelVisible(bool isVisible)
		{
			IsPhoneModelVisible = isVisible;

			foreach (Renderer phoneRenderer in phoneModelRenderers)
			{
				phoneRenderer.enabled = isVisible;
			}
		}

		private void ShowTransientHint(string hint)
		{
			_transientHint = hint;
			_transientHintUntil = Time.time + TRANSIENT_HINT_SECONDS;
		}

		// Короткое сообщение (успех/неудача) важнее постоянного; без калибровки висит инструкция —
		// но только если клинок включён, иначе до первого включения она висела бы без повода.
		private string CurrentHint()
		{
			if (Time.time < _transientHintUntil)
			{
				return _transientHint;
			}

			return IsIgnited && !IsCalibrated ? NOT_CALIBRATED_HINT : null;
		}

		// Коллайдер выключаем сразу, а не по концу анимации — для прототипа не важно, что на
		// середине выезда клинок уже/еще не блокирует: геймплейных последствий не считаем.
		// Пока крутится анимация (_igniteCoroutine != null) — повторный тоггл игнорируем, иначе
		// повторное нажатие (пробел, кнопка громкости или чит) обрывает анимацию на середине и
		// запускает реверс.
		public void ToggleIgnition()
		{
			if (_igniteCoroutine != null)
			{
				return;
			}

			IsIgnited = !IsIgnited;

			_bladeCollider ??= _bladeTransform != null ? _bladeTransform.GetComponent<Collider>() : null;
			if (_bladeCollider != null)
			{
				_bladeCollider.enabled = IsIgnited;
			}

			_igniteCoroutine = StartCoroutine(AnimateIgnition(IsIgnited));

			Feedback?.Notify(IsIgnited ? SaberFeedbackEvent.PowerOn : SaberFeedbackEvent.PowerOff);

			// Калибруемся заново при каждом включении (поза 3, боевая нейтраль) — выключение калибровку
			// не трогает. Активация дрона — одноразовая защёлка внутри DroneDuelManager, повторные
			// включения/выключения клинка её не трогают.
			if (IsIgnited)
			{
				CalibrateForPose3();
				_duelManager.ActivateSaber();
			}
		}

		// Скейлим только Y у _bladePivotTransform (родитель _bladeTransform, сдвинутый в основание
		// клинка) — лезвие выезжает из рукояти, толщина (X/Z) не меняется.
		private IEnumerator AnimateIgnition(bool isIgnited)
		{
			if (_bladePivotTransform == null)
			{
				_igniteCoroutine = null;
				yield break;
			}

			float from = _bladePivotTransform.localScale.y;
			float to = isIgnited ? 1f : 0f;
			float elapsed = 0f;

			while (elapsed < IGNITE_ANIMATION_SECONDS)
			{
				elapsed += Time.deltaTime;
				Vector3 scale = _bladePivotTransform.localScale;
				scale.y = Mathf.Lerp(from, to, elapsed / IGNITE_ANIMATION_SECONDS);
				_bladePivotTransform.localScale = scale;
				yield return null;
			}

			Vector3 finalScale = _bladePivotTransform.localScale;
			finalScale.y = to;
			_bladePivotTransform.localScale = finalScale;
			_igniteCoroutine = null;
		}
	}
}
