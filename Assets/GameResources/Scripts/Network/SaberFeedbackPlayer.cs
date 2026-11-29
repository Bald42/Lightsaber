using System.Collections;
using Lightsaber.Game;
using UnityEngine;

namespace Lightsaber.Network
{
	// Само проигрывание фидбека на телефоне — без Mirror. Вынесено из SaberFeedbackNetwork, чтобы
	// это работало и без сетевого подключения (см. TestLightsaber-сцена и 7_SaberFeedback.md):
	// там сцена инстанцирует этот компонент напрямую и зовёт Notify из чит-кнопок, минуя сеть.
	// В боевом прохождении SaberFeedbackNetwork — тонкая прослойка поверх этого же Notify.
	public class SaberFeedbackPlayer : MonoBehaviour, ISaberFeedbackReceiver
	{
		private const float FLASH_BLINK_SECONDS = 0.08f;
		private const float HUM_BASE_VOLUME = 0.5f;

		// Не const, а статические поля — чтобы крутить вживую из чита (FeedbackCheatTab) без
		// пересборки, прямо на реальном телефоне. Стартовые значения — не финал.
		// Порог, выше которого скорость взмаха вообще считается "вжухом".
		public static float SwingMinSpeedDegPerSec { get; set; } = 60f;
		// Скорость, при которой вжух уже играет на полной громкости. Было 720 (2 оборота в
		// секунду) — по логам с реального телефона обычные взмахи дают 60-90°/с, что рядом с таким
		// потолком давало громкость в районе 5% (на слух — тишина).
		public static float SwingMaxSpeedDegPerSec { get; set; } = 300f;
		// Общий множитель громкости фидбека (гул + вжух + разовые звуки) — семплы сами по себе
		// тихие (hum_loop.wav был записан на −52дБ в среднем, см. 7_SaberFeedback.md), и даже на
		// максимальной громкости телефона еле слышны. Пока правим множителем, не трогая исходники
		// повторно на каждую жалобу.
		public static float VolumeMultiplier { get; set; } = 1f;
		// Гистерезис: новый "вжух" разрешаем только после того, как скорость упала заметно ниже
		// порога срабатывания — иначе на скорости, дрожащей около порога, звук бы сыпался почти
		// каждый кадр.
		private const float SWING_RESET_SPEED_DEG_PER_SEC = 40f;
		// Громкость не даём упасть совсем до нуля — даже взмах на самом пороге должен быть слышен,
		// иначе кажется, что вжух не сработал (хотя по логу он сработал).
		private const float SWING_MIN_VOLUME = 0.3f;
		private const float SWING_MIN_PITCH = 0.8f;
		private const float SWING_MAX_PITCH = 1.6f;

		// Характерное время сглаживания (не доля за кадр) — чувствительность не зависит от FPS.
		private const float SWING_SMOOTHING_SECONDS = 0.1f;

		[SerializeField] private AudioSource _audioSource;
		[SerializeField] private AudioSource _humAudioSource;
		[SerializeField] private AudioSource _swingAudioSource;
		[SerializeField] private AudioClip _deflectedClip;
		[SerializeField] private AudioClip _powerOnClip;
		[SerializeField] private AudioClip _powerOffClip;

		private bool _isIgnited = true;
		private float _smoothedSwingSpeedDegPerSec;
		private bool _canTriggerSwing = true;

		// На реальном телефоне скорость взмаха берём из Input.gyro.rotationRate — так и остаётся
		// по умолчанию (null). В TestLightsaber-сцене на хосте/редакторе настоящего гироскопа нет,
		// поэтому там этот фидбек получает скорость от симулятора мыши через это поле вместо гироскопа.
		public Vector3? RotationRateOverride { get; set; }

		// Этот класс ничего не знает про Mirror/isLocalPlayer — в бою его включает
		// SaberFeedbackNetwork.OnStartLocalPlayer() (только на той копии сетевого объекта, что
		// принадлежит телефону), а в TestLightsaber-сцене — TestLightsaberBootstrap сразу при
		// старте. По умолчанию false, чтобы без явного включения гул/вжух нигде не играли сами.
		public bool IsActive { get; set; }

		// Для отладочного оверлея в TestLightsaber-сцене — посмотреть, долетает ли сглаженная
		// скорость до порога SWING_MIN_SPEED_DEG_PER_SEC, когда на слух непонятно, сработал вжух
		// или нет (тихий PlayOneShot у самого порога почти не слышно).
		public float SmoothedSwingSpeedDegPerSec => _smoothedSwingSpeedDegPerSec;
		public bool CanTriggerSwing => _canTriggerSwing;

		private void Update()
		{
			if (!IsActive)
				return;

			bool shouldHum = _isIgnited && SaberFeedbackPrefs.IsSoundEnabled;
			if (_humAudioSource != null && _humAudioSource.isPlaying != shouldHum)
			{
				if (shouldHum)
				{
					_humAudioSource.Play();
				}
				else
				{
					_humAudioSource.Stop();
				}
			}

			if (_humAudioSource != null)
			{
				_humAudioSource.volume = HUM_BASE_VOLUME * VolumeMultiplier;
			}

			UpdateSwingSound();
		}

		public void Notify(SaberFeedbackEvent feedbackEvent)
		{
			switch (feedbackEvent)
			{
				// Урон игроку — вибрация/вспышка больше не играют (это теперь только у Deflected,
				// попадание по клинку), вместо них просто заметный лог для теста/отладки.
				case SaberFeedbackEvent.Hit:
					Debug.Log("<color=red>[SaberFeedbackPlayer] Попадание в игрока (Hit)</color>");
					break;

				case SaberFeedbackEvent.Deflected:
					if (SaberFeedbackPrefs.IsVibrationEnabled)
					{
						Handheld.Vibrate();
					}

					if (SaberFeedbackPrefs.IsFlashEnabled)
					{
						StartCoroutine(WeakFlash());
					}

					PlaySound(_deflectedClip);
					break;

				case SaberFeedbackEvent.PowerOn:
					_isIgnited = true;
					PlaySound(_powerOnClip);
					break;

				case SaberFeedbackEvent.PowerOff:
					_isIgnited = false;
					PlaySound(_powerOffClip);
					break;
			}
		}

		private void PlaySound(AudioClip clip)
		{
			if (!SaberFeedbackPrefs.IsSoundEnabled || clip == null || _audioSource == null)
				return;

			_audioSource.pitch = 1f;
			_audioSource.PlayOneShot(clip, VolumeMultiplier);
		}

		// "Вжух" — одноразовый звук на каждый взмах, а не непрерывный луп: семпл — это разовый жест
		// (тихо → громко → тихо), а не гудящая текстура, зациклить его без щелчков/дребезга нельзя
		// (см. обсуждение в 7_SaberFeedback.md). Поэтому ловим момент, когда сглаженная скорость
		// впервые пересекает порог сверху, и проигрываем семпл один раз с громкостью/pitch от этой
		// скорости. SWING_RESET — гистерезис: новый вжух разрешаем только после того, как скорость
		// опустилась заметно ниже порога, иначе на дрожащей около порога скорости звук сыпался бы
		// каждый кадр. rotationRate сглаживаем экспоненциально (EMA) — сырой сигнал гироскопа шумный.
		private void UpdateSwingSound()
		{
			if (_swingAudioSource == null || _swingAudioSource.clip == null)
				return;

			Vector3 rotationRate = RotationRateOverride ?? Input.gyro.rotationRate;
			float rawSpeedDegPerSec = _isIgnited ? rotationRate.magnitude * Mathf.Rad2Deg : 0f;
			float lerpFactor = 1f - Mathf.Exp(-Time.deltaTime / SWING_SMOOTHING_SECONDS);
			_smoothedSwingSpeedDegPerSec = Mathf.Lerp(_smoothedSwingSpeedDegPerSec, rawSpeedDegPerSec, lerpFactor);

			if (_canTriggerSwing && SaberFeedbackPrefs.IsSoundEnabled &&
				_smoothedSwingSpeedDegPerSec >= SwingMinSpeedDegPerSec)
			{
				float speedFraction = Mathf.Clamp01(Mathf.InverseLerp(SwingMinSpeedDegPerSec,
					SwingMaxSpeedDegPerSec, _smoothedSwingSpeedDegPerSec));
				float volume = Mathf.Lerp(SWING_MIN_VOLUME, 1f, speedFraction) * VolumeMultiplier;
				_swingAudioSource.pitch = Mathf.Lerp(SWING_MIN_PITCH, SWING_MAX_PITCH, speedFraction);
				_swingAudioSource.PlayOneShot(_swingAudioSource.clip, volume);
				_canTriggerSwing = false;
				Debug.Log($"<color=green>[SaberFeedbackPlayer] Вжух сработал: скорость=" +
					$"{_smoothedSwingSpeedDegPerSec:F0}°/с, громкость={volume:F2}, " +
					$"pitch={_swingAudioSource.pitch:F2}</color>");
			}
			else if (!_canTriggerSwing && _smoothedSwingSpeedDegPerSec <= SWING_RESET_SPEED_DEG_PER_SEC)
			{
				_canTriggerSwing = true;
				Debug.Log($"[SaberFeedbackPlayer] Вжух взведён заново: скорость={_smoothedSwingSpeedDegPerSec:F0}°/с");
			}
		}

		private IEnumerator WeakFlash()
		{
			AndroidFlashlight.SetTorch(true);
			yield return new WaitForSeconds(FLASH_BLINK_SECONDS);
			AndroidFlashlight.SetTorch(false);
		}
	}
}
