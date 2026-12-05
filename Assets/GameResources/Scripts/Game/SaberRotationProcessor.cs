using UnityEngine;

namespace Lightsaber.Game
{
	// Чистая математика поворота меча: без Mirror, без Zenject-атрибутов,
	// один экземпляр на игрока, создаётся снаружи (см. SaberView).
	// меч = калибровка * поправкаМира * конвертация(raw) * поправкаХвата
	public class SaberRotationProcessor
	{
		// Выбранная для калибровки ось ближе 30° к вертикали: по ней не понять сторону света,
		// калибровку пропускаем.
		private const float MIN_REFERENCE_HORIZONTAL = 0.5f;

		// Поворот мира, умножается слева: у гироскопа Android небо по оси Z, у Unity по Y.
		// Это факт систем координат, а не настройка, — поэтому константа, а не поле в SaberSettings.
		private static readonly Quaternion WORLD_CORRECTION = Quaternion.Euler(90f, 0f, 0f);

		private readonly SaberSettings _settings;
		private Quaternion _calibrationYaw = Quaternion.identity;

		public SaberRotationProcessor(SaberSettings settings)
		{
			_settings = settings;
		}

		public Quaternion Process(Quaternion rawAttitude, Vector3 rawRotationRate)
		{
			return _calibrationYaw * Uncalibrated(Predict(rawAttitude, rawRotationRate));
		}

		// Калибровка меняет только поворот вокруг вертикали (docs/features/4_SaberRotation.md, п.4).
		// localAxis — какая локальная ось рукояти горизонтальна в текущей позе хвата (Vector3.up —
		// поза 1, клинок горизонтален; Vector3.right — поза 3, клинок вертикален, горизонтальна
		// боковая ось, см. SaberView.CalibrateForPose3). Её проекцию на пол доворачиваем на
		// CalibrationTargetYaw.
		public bool Calibrate(Quaternion currentRawAttitude, Vector3 localAxis)
		{
			Vector3 reference = Uncalibrated(currentRawAttitude) * localAxis;
			Vector3 referenceFlat = new Vector3(reference.x, 0f, reference.z);

			if (referenceFlat.magnitude < MIN_REFERENCE_HORIZONTAL)
			{
				return false;
			}

			// SignedAngle вокруг Vector3.up, а не FromToRotation: при развороте ровно на 180°
			// FromToRotation может выбрать ось наклона вместо вертикали.
			Vector3 target = Quaternion.Euler(0f, _settings.CalibrationTargetYaw, 0f) * Vector3.forward;
			float yaw = Vector3.SignedAngle(referenceFlat, target, Vector3.up);
			_calibrationYaw = Quaternion.AngleAxis(yaw, Vector3.up);
			return true;
		}

		public void ResetCalibration()
		{
			_calibrationYaw = Quaternion.identity;
		}

		// rotationRate — угловая скорость в своей же (сырой) системе координат телефона, поэтому
		// довороток умножается справа, как и поправка хвата (та же логика: поворот в локальных
		// осях — справа). Калибровки это не касается: Calibrate() берёт нетронутый raw attitude.
		private Quaternion Predict(Quaternion rawAttitude, Vector3 rawRotationRate)
		{
			float angleDegrees = rawRotationRate.magnitude * Mathf.Rad2Deg * _settings.PredictionSeconds;
			Quaternion delta = Quaternion.AngleAxis(angleDegrees, rawRotationRate.normalized);
			return rawAttitude * delta;
		}

		private Quaternion Uncalibrated(Quaternion rawAttitude)
		{
			return WORLD_CORRECTION * ConvertToUnity(rawAttitude) * Quaternion.Euler(_settings.GripCorrectionEuler);
		}

		// Гироскоп правосторонний, Unity левосторонняя — пример из документации Unity (Gyroscope).
		private static Quaternion ConvertToUnity(Quaternion q)
		{
			return new Quaternion(q.x, q.y, -q.z, -q.w);
		}
	}
}
