using System.Collections;
using Lightsaber.Game;
using Mirror;
using UnityEngine;

namespace Lightsaber.Network
{
	// Канал хост → телефон для фидбека меча: вибрация и фонарик сейчас, звук ляжет в тот же
	// Notify позже, без новых RPC. Сосед SaberPlayerNetwork на объекте игрока: тот отвечает за
	// приём гироскопа, этот — за отдачу фидбека обратно на телефон.
	public class SaberFeedbackNetwork : NetworkBehaviour, ISaberFeedbackReceiver
	{
		// Без плагина Handheld.Vibrate и AndroidFlashlight не различают силу/яркость — "сильнее"
		// делаем двумя короткими импульсами подряд вместо одного (бэклог на вибро-плагин — IDEAS.md).
		private const float STRONG_PULSE_GAP_SECONDS = 0.15f;
		private const float FLASH_BLINK_SECONDS = 0.08f;
		private const float FLASH_GAP_SECONDS = 0.12f;

		public void Notify(SaberFeedbackEvent feedbackEvent)
		{
			if (!isServer)
				return;

			RpcPlayFeedback(feedbackEvent);
		}

		[TargetRpc]
		private void RpcPlayFeedback(SaberFeedbackEvent feedbackEvent)
		{
			if (!isLocalPlayer)
				return;

			if (feedbackEvent == SaberFeedbackEvent.Hit)
			{
				if (SaberFeedbackPrefs.IsVibrationEnabled)
				{
					StartCoroutine(StrongVibration());
				}

				if (SaberFeedbackPrefs.IsFlashEnabled)
				{
					StartCoroutine(StrongFlash());
				}

				return;
			}

			if (SaberFeedbackPrefs.IsVibrationEnabled)
			{
				Handheld.Vibrate();
			}

			if (SaberFeedbackPrefs.IsFlashEnabled)
			{
				StartCoroutine(WeakFlash());
			}
		}

		private IEnumerator StrongVibration()
		{
			Handheld.Vibrate();
			yield return new WaitForSeconds(STRONG_PULSE_GAP_SECONDS);
			Handheld.Vibrate();
		}

		private IEnumerator WeakFlash()
		{
			AndroidFlashlight.SetTorch(true);
			yield return new WaitForSeconds(FLASH_BLINK_SECONDS);
			AndroidFlashlight.SetTorch(false);
		}

		private IEnumerator StrongFlash()
		{
			AndroidFlashlight.SetTorch(true);
			yield return new WaitForSeconds(FLASH_BLINK_SECONDS);
			AndroidFlashlight.SetTorch(false);
			yield return new WaitForSeconds(FLASH_GAP_SECONDS);
			AndroidFlashlight.SetTorch(true);
			yield return new WaitForSeconds(FLASH_BLINK_SECONDS);
			AndroidFlashlight.SetTorch(false);
		}
	}
}
