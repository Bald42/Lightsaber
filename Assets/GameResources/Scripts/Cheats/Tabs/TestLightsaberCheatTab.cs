using Lightsaber.Core.Loading;
using Lightsaber.Game;
using Lightsaber.Network;
using UnityEngine;
using Zenject;

namespace Lightsaber.Cheats
{
	// В отличие от остальных читов — без деления на хост/телефон: сцена TestLightsaber полностью
	// локальная (без сети, см. 7_SaberFeedback.md), поэтому кнопки одинаково полезны на обоих
	// устройствах, и тест можно открыть из любой сцены.
	public class TestLightsaberCheatTab : CheatTab
	{
		protected override string Name => "TestLightsaber";

		private const string SCENE_NAME = "TestLightsaber";
		private const string LOBBY_SCENE_NAME = "Lobby";

		[Inject] private readonly ISaberPlayerRegistryReadOnly _registry;

		public override void Initialize()
		{
			AddButton("Открыть TestLightsaber", () => ScenesLoader.LoadScene(SCENE_NAME));
			AddButton("Назад в лобби", () => ScenesLoader.LoadScene(LOBBY_SCENE_NAME));

			AddButton("Удар по клинку (Deflected)", () => NotifyFeedback(SaberFeedbackEvent.Deflected));
			AddButton("Урон игроку (Hit)", () => NotifyFeedback(SaberFeedbackEvent.Hit));
			AddButton("Вкл/выкл клинка", ToggleIgnition);
			AddButton("Калибровать (поза 1)", Calibrate);
			AddButton("Калибровать (поза 3)", CalibrateForPose3);
		}

		// Ищем лениво по кнопке, а не кэшируем при Initialize — сцена TestLightsaber может быть
		// ещё не загружена в момент, когда читы инициализируются (они глобальные, живут с запуска).
		private void NotifyFeedback(SaberFeedbackEvent feedbackEvent)
		{
			SaberFeedbackPlayer player = Object.FindFirstObjectByType<SaberFeedbackPlayer>();
			if (player == null)
			{
				Debug.LogWarning("[TestLightsaberCheatTab] SaberFeedbackPlayer не найден — открой сцену TestLightsaber.");
				return;
			}

			player.Notify(feedbackEvent);
		}

		private void ToggleIgnition()
		{
			if (_registry.Players.Count == 0)
			{
				Debug.LogWarning("[TestLightsaberCheatTab] Клинок не найден — открой сцену TestLightsaber.");
				return;
			}

			_registry.Players[0].ToggleIgnition();
		}

		// Обычный чит калибровки (SaberCheatTab) — только для хоста: на телефоне в TestLightsaber
		// откалиброваться иначе было нечем, если автокалибровка в SaberView промахнулась при старте
		// сцены (клинок держали не горизонтально первые 0.3с) — тогда постоянно висела подсказка
		// "Не откалибровано" на весь экран, которая, похоже, и глушила кнопки SRDebugger под ней.
		private void Calibrate()
		{
			if (_registry.Players.Count == 0)
			{
				Debug.LogWarning("[TestLightsaberCheatTab] Клинок не найден — открой сцену TestLightsaber.");
				return;
			}

			_registry.Players[0].Calibrate();
		}

		private void CalibrateForPose3()
		{
			if (_registry.Players.Count == 0)
			{
				Debug.LogWarning("[TestLightsaberCheatTab] Клинок не найден — открой сцену TestLightsaber.");
				return;
			}

			_registry.Players[0].CalibrateForPose3();
		}
	}
}
