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
		}
	}
}
