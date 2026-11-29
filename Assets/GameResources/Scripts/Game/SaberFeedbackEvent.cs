namespace Lightsaber.Game
{
	// Что сообщить игроку физически (вибрация, вспышка, звук) — повод для фидбека, не деталь
	// дуэли. DroneDuelManager сам этот enum не использует, его разводит по событиям
	// DroneDamaged/PlayerDamaged Lightsaber.Network.SaberFeedbackManager; PowerOn/PowerOff шлёт
	// напрямую SaberView при включении/выключении клинка.
	public enum SaberFeedbackEvent
	{
		None = 0,
		Deflected = 1,
		Hit = 2,
		PowerOn = 3,
		PowerOff = 4
	}
}
