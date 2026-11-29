namespace Lightsaber.Game
{
	// Абстракция "получатель фидбека", чтобы Lightsaber.Game не знал про Mirror — реализация
	// (отдача на телефон) живёт в Lightsaber.Network.SaberFeedbackNetwork.
	public interface ISaberFeedbackReceiver
	{
		void Notify(SaberFeedbackEvent feedbackEvent);
	}
}
