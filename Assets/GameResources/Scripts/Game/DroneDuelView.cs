using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using Zenject;

namespace Lightsaber.Game
{
	// Фидбек по урону без цифр (см. docs/features/6_DroneDuel.md, п.7): дрон мигает красным и звучит,
	// у игрока — красная виньетка на экране и случайный стон. Конца дуэли нет — это чисто
	// "попадание засчиталось".
	public class DroneDuelView : MonoBehaviour
	{
		private const float DRONE_FLASH_SECONDS = 0.15f;
		private const float VIGNETTE_FADE_SECONDS = 0.4f;
		private const float VIGNETTE_PEAK_ALPHA = 0.45f;

		[Inject] private IDroneDuelManagerReadOnly _duelManager;

		[SerializeField] private Renderer[] _droneRenderers;
		[SerializeField] private Material _droneHitMaterial;
		[SerializeField] private Image _playerVignetteImage;
		[SerializeField] private AudioSource playerHurtAudioSource;
		[SerializeField] private AudioClip[] playerHurtClips;
		[SerializeField] private AudioSource droneHurtAudioSource;
		[SerializeField] private AudioClip droneHurtClip;

		private Material[] _droneOriginalMaterials;
		private Coroutine _droneFlashRoutine;
		private Coroutine _vignetteRoutine;
		private int _lastHurtClipIndex;

		private void Awake()
		{
			_droneOriginalMaterials = new Material[_droneRenderers.Length];
			for (int i = 0; i < _droneRenderers.Length; i++)
			{
				_droneOriginalMaterials[i] = _droneRenderers[i].sharedMaterial;
			}
		}

		private void OnEnable()
		{
			_duelManager.DroneDamaged += DroneDamagedHandle;
			_duelManager.PlayerDamaged += PlayerDamagedHandle;
		}

		private void OnDisable()
		{
			_duelManager.DroneDamaged -= DroneDamagedHandle;
			_duelManager.PlayerDamaged -= PlayerDamagedHandle;
		}

		private void DroneDamagedHandle()
		{
			if (_droneFlashRoutine != null)
			{
				StopCoroutine(_droneFlashRoutine);
			}

			_droneFlashRoutine = StartCoroutine(DroneFlashRoutine());
			droneHurtAudioSource.PlayOneShot(droneHurtClip);
		}

		private void PlayerDamagedHandle()
		{
			if (_vignetteRoutine != null)
			{
				StopCoroutine(_vignetteRoutine);
			}

			_vignetteRoutine = StartCoroutine(VignetteFadeRoutine());
			PlayRandomHurtClip();
		}

		// Сдвиг от прошлого клипа минимум на 1 — один и тот же стон не играет дважды подряд.
		// Play, а не PlayOneShot: новый стон обрывает прошлый, голос не накладывается сам на себя.
		private void PlayRandomHurtClip()
		{
			int offset = Random.Range(1, playerHurtClips.Length);
			_lastHurtClipIndex = (_lastHurtClipIndex + offset) % playerHurtClips.Length;

			playerHurtAudioSource.clip = playerHurtClips[_lastHurtClipIndex];
			playerHurtAudioSource.Play();
		}

		private IEnumerator DroneFlashRoutine()
		{
			for (int i = 0; i < _droneRenderers.Length; i++)
			{
				_droneRenderers[i].sharedMaterial = _droneHitMaterial;
			}

			yield return new WaitForSeconds(DRONE_FLASH_SECONDS);

			for (int i = 0; i < _droneRenderers.Length; i++)
			{
				_droneRenderers[i].sharedMaterial = _droneOriginalMaterials[i];
			}

			_droneFlashRoutine = null;
		}

		private IEnumerator VignetteFadeRoutine()
		{
			float elapsed = 0f;
			Color color = _playerVignetteImage.color;

			while (elapsed < VIGNETTE_FADE_SECONDS)
			{
				elapsed += Time.deltaTime;
				color.a = Mathf.Lerp(VIGNETTE_PEAK_ALPHA, 0f, elapsed / VIGNETTE_FADE_SECONDS);
				_playerVignetteImage.color = color;
				yield return null;
			}

			color.a = 0f;
			_playerVignetteImage.color = color;
			_vignetteRoutine = null;
		}
	}
}
