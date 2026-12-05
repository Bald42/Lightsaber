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
		public bool IsIgnited { get; private set; } = true;
		public bool IsPhoneModelVisible { get; private set; }
		public ISaberFeedbackReceiver Feedback { get; private set; }

		[Inject] private SaberSettings _settings;
		[Inject] private ISaberPlayerRegistry _registry;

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

		// Первые пакеты после Input.gyro.enabled = true (SaberPlayerNetwork) гироскоп ещё не
		// устоялся (сенсор-фьюжн Android не успевает сойтись) — калибровка по ним вслепую
		// может промахнуться. Ждём немного перед первой попыткой автокалибровки.
		private const float AUTO_CALIBRATION_DELAY_SECONDS = 0.3f;
		private const string NOT_CALIBRATED_HINT = "Не откалибровано: телефон на стол экраном вверх, " +
			"динамиком к монитору, или Calibrate в читах";
		private const string FAILED_HINT = "Калибровка не прошла: клинок почти вертикальный, положи телефон на стол";
		private const string SUCCESS_HINT = "Откалибровано";

		private SaberRotationProcessor _processor;
		private Rigidbody _rigidbody;
		private Collider _bladeCollider;
		private Coroutine _igniteCoroutine;
		private bool _hasAutoCalibrated;
		private float _firstPacketTime = -1f;
		private GUIStyle _hintStyle;
		private string _transientHint;
		private float _transientHintUntil;

		// Модель телефона по умолчанию спрятана: в игре виден только меч (рукоять и клинок).
		// Включается читом "Show phone model".
		private void Awake()
		{
			SetPhoneModelVisible(false);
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

		// Временное упрощение ввода: пробел на хосте включает/выключает клинок (в идеале — свайп
		// или кнопка громкости с телефона, см. docs/IDEAS.md, но это отдельная и непростая
		// механика). Калибровка на Space больше не висит — она либо автоматическая, либо через
		// "Calibrate" в чите (SaberCheatTab), поэтому клавиша освободилась без потери функции.
		// Лежит здесь, а не в SaberPlayerNetwork, т.к. SaberView существует только на хосте (есть
		// физическая клавиатура), а SaberPlayerNetwork — сетевой компонент телефона.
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

		public void Calibrate()
		{
			_processor ??= new SaberRotationProcessor(_settings);

			if (_processor.Calibrate(LastRawAttitude))
			{
				IsCalibrated = true;
				ShowTransientHint(SUCCESS_HINT);
				return;
			}

			ShowTransientHint(FAILED_HINT);
			Debug.LogWarning("[SaberView] Калибровка пропущена: клинок почти вертикален. " +
				"Положи телефон на стол экраном вверх, динамиком к монитору.");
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

			// Автокалибровка (docs/IDEAS.md, "Калибровка автоматически на старте"): считаем, что
			// телефон в этот момент лежит в позе 1, и калибруемся сами, без пробела/чита. Ждём
			// AUTO_CALIBRATION_DELAY_SECONDS с первого пакета — даём гироскопу устояться. Одна
			// попытка: не получилось — дальше калибровка только руками. Уже откалиброванный меч
			// (например, тестовая сцена калибруется сама по позе 1 и стартует в позе 3) не трогаем.
			if (!_hasAutoCalibrated && !IsCalibrated)
			{
				if (_firstPacketTime < 0f)
				{
					_firstPacketTime = Time.time;
				}
				else if (Time.time - _firstPacketTime >= AUTO_CALIBRATION_DELAY_SECONDS)
				{
					_hasAutoCalibrated = true;
					Calibrate();
				}
			}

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

		// Короткое сообщение (успех/неудача) важнее постоянного; без калибровки висит инструкция.
		private string CurrentHint()
		{
			if (Time.time < _transientHintUntil)
			{
				return _transientHint;
			}

			return IsCalibrated ? null : NOT_CALIBRATED_HINT;
		}

		// Коллайдер выключаем сразу, а не по концу анимации — для прототипа не важно, что на
		// середине выезда клинок уже/еще не блокирует: геймплейных последствий не считаем.
		// Пока крутится анимация (_igniteCoroutine != null) — повторный тоггл игнорируем, иначе
		// повторное нажатие (пробел или чит) обрывает анимацию на середине и запускает реверс.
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
