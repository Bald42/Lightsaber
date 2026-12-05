using System;

namespace Lightsaber.Game
{
	public interface IDroneDuelManagerReadOnly
	{
		int DroneHp { get; }
		int PlayerHp { get; }
		bool IsSaberActivated { get; }

		event Action DroneDamaged;
		event Action PlayerDamaged;
		event Action Deflected;
		event Action SaberActivated;
	}
}
