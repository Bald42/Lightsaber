namespace Lightsaber.Game
{
	public interface IDroneDuelManager : IDroneDuelManagerReadOnly
	{
		void DamageDrone();
		void DamagePlayer();
		void Deflect();
		void ActivateSaber();
		void SetDroneHp(int value);
		void SetPlayerHp(int value);
		void ResetDuel();
	}
}
