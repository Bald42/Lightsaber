namespace Lightsaber.Game
{
	// Что сообщить игроку физически (вибрация сейчас, звук/вспышка позже) — повод для фидбека,
	// не деталь дуэли. DroneDuelManager сам этот enum не использует, его разводит по событиям
	// DroneDamaged/PlayerDamaged Lightsaber.Network.SaberFeedbackManager.
	public enum SaberFeedbackEvent
	{
		Deflected,
		Hit
	}
}
