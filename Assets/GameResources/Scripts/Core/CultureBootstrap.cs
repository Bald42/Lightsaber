using System.Globalization;
using System.Threading;
using UnityEngine;

namespace Lightsaber.Core
{
	// На телефоне с русской локалью System.Double.Parse/ToString по умолчанию ждёт запятую
	// дробным разделителем — а SRDebugger (SRNumberButton.Apply, чужой код в Plugins) парсит
	// текст поля как "0.4" (точка) через double.Parse без культуры и падает с FormatException
	// на каждый тап по стрелке числового чита. RuntimeInitializeOnLoadMethod отрабатывает до
	// загрузки первой сцены — раньше любого Parse/ToString в игре.
	public static class CultureBootstrap
	{
		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
		private static void SetInvariantCulture()
		{
			CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
			Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
		}
	}
}
