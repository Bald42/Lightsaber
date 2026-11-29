using Lightsaber.Game;
using Mirror;
using UnityEngine;

namespace Lightsaber.Network
{
	// Канал хост → телефон для фидбека меча: решения хоста (попал снаряд, сработал тоггл) летят
	// одним TargetRpc — задержка в один пакет роли не играет. Само проигрывание (звук, вибрация,
	// фонарик, гул/вжух от локального гироскопа) этот класс больше не делает — это SaberFeedbackPlayer
	// (без Mirror, см. его комментарий), здесь только пересылка события на него. Соседи на объекте
	// игрока: SaberPlayerNetwork отвечает за приём гироскопа на сервере, этот — за доставку фидбека.
	public class SaberFeedbackNetwork : NetworkBehaviour, ISaberFeedbackReceiver
	{
		[SerializeField] private SaberFeedbackPlayer _player;

		// SaberFeedbackPlayer сам не знает про Mirror и isLocalPlayer, поэтому гул/вжух (которые
		// тикают в его Update) по умолчанию выключены (IsActive = false) — включаем их только на
		// той копии сетевого объекта, что реально принадлежит телефону. Без этого гул/вжух играли
		// бы on на ВСЕХ копиях объекта, включая серверную на хосте.
		public override void OnStartLocalPlayer()
		{
			base.OnStartLocalPlayer();
			_player.IsActive = true;
		}

		public void Notify(SaberFeedbackEvent feedbackEvent)
		{
			if (!isServer)
				return;

			RpcPlayFeedback(feedbackEvent);
		}

		[TargetRpc]
		private void RpcPlayFeedback(SaberFeedbackEvent feedbackEvent)
		{
			if (!isLocalPlayer)
				return;

			_player.Notify(feedbackEvent);
		}
	}
}
