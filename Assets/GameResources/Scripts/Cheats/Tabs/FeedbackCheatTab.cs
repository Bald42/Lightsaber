using Lightsaber.Network;
using Zenject;

namespace Lightsaber.Cheats
{
	// Настройки фидбека меча — PlayerPrefs через SaberFeedbackPrefs.
	// TODO: переделать правильно на нормальные сейвы и настройки.
	public class FeedbackCheatTab : CheatTab
	{
		protected override string Name => "Feedback";

		[Inject] private readonly INetworkRoleManagerReadOnly _networkRoleManager;

		// Только на телефоне — вибрация/вспышка/звук физически происходят там же.
		public override void Initialize()
		{
			if (_networkRoleManager.CurrentRole != NetworkRole.Client)
			{
				return;
			}

			AddOption("Вибрация", () => SaberFeedbackPrefs.IsVibrationEnabled,
				value => SaberFeedbackPrefs.IsVibrationEnabled = value);
			AddOption("Вспышка", () => SaberFeedbackPrefs.IsFlashEnabled,
				value => SaberFeedbackPrefs.IsFlashEnabled = value);
			AddOption("Звук", () => SaberFeedbackPrefs.IsSoundEnabled,
				value => SaberFeedbackPrefs.IsSoundEnabled = value);

			AddOption("Порог вжуха, °/с", () => SaberFeedbackPlayer.SwingMinSpeedDegPerSec,
				value => SaberFeedbackPlayer.SwingMinSpeedDegPerSec = value);
			AddOption("Потолок громкости вжуха, °/с", () => SaberFeedbackPlayer.SwingMaxSpeedDegPerSec,
				value => SaberFeedbackPlayer.SwingMaxSpeedDegPerSec = value);
			AddOption("Громкость фидбека (множитель)", () => SaberFeedbackPlayer.VolumeMultiplier,
				value => SaberFeedbackPlayer.VolumeMultiplier = value);
			AddOption("Громкость вжуха (множитель)", () => SaberFeedbackPlayer.SwingVolumeMultiplier,
				value => SaberFeedbackPlayer.SwingVolumeMultiplier = value);
			AddOption("Кулдаун перевзвода вжуха, с", () => SaberFeedbackPlayer.SwingRetriggerCooldownSeconds,
				value => SaberFeedbackPlayer.SwingRetriggerCooldownSeconds = value);

			// Кнопки громкости перехвачены игрой (не крутят системную громкость) — фиксируем её
			// сами. Сеттер сразу применяет на устройстве, отдельной кнопки "применить" не нужно.
			AddOption("Громкость медиа, %", () => AndroidVolume.MediaVolumePercent,
				value => AndroidVolume.MediaVolumePercent = value);
		}
	}
}
