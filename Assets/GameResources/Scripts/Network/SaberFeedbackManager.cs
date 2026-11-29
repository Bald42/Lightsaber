using System;
using Lightsaber.Game;
using Zenject;

namespace Lightsaber.Network
{
	// Сводит события дуэли (Lightsaber.Game, без Mirror) с фидбеком на телефон — чтобы
	// DroneDuelManager оставался чистой логикой без сети. Пока игрок один — шлёт фидбек всем
	// зарегистрированным мечам; когда дуэль научится различать игроков, различать получателя
	// будет она, а не этот класс.
	public class SaberFeedbackManager : IInitializable, IDisposable
	{
		private readonly IDroneDuelManagerReadOnly _duelManager;
		private readonly ISaberPlayerRegistryReadOnly _playerRegistry;

		public SaberFeedbackManager(IDroneDuelManagerReadOnly duelManager, ISaberPlayerRegistryReadOnly playerRegistry)
		{
			_duelManager = duelManager;
			_playerRegistry = playerRegistry;
		}

		public void Initialize()
		{
			_duelManager.Deflected += OnDeflected;
			_duelManager.PlayerDamaged += OnHit;
		}

		public void Dispose()
		{
			_duelManager.Deflected -= OnDeflected;
			_duelManager.PlayerDamaged -= OnHit;
		}

		private void OnDeflected()
		{
			Notify(SaberFeedbackEvent.Deflected);
		}

		private void OnHit()
		{
			Notify(SaberFeedbackEvent.Hit);
		}

		private void Notify(SaberFeedbackEvent feedbackEvent)
		{
			foreach (SaberView player in _playerRegistry.Players)
			{
				player.Feedback?.Notify(feedbackEvent);
			}
		}
	}
}
