using System.Collections.Generic;
using UnityEngine;

namespace Lightsaber.Game
{
	// След от меча. Каждый кадр запоминаем положение основания и кончика клинка и рисуем полосу
	// между соседними записями. Полоса строится в мировых координатах и рисуется напрямую
	// (Graphics.DrawMesh), а не дочерним объектом — иначе след ехал бы вместе с мечом.
	// Длина следа считается по времени, а не по числу кадров: на разном FPS хоста он одинаковый.
	// Основание и кончик — пустышки на BladePivot: при анимации включения клинка они сходятся
	// и разъезжаются вместе с ним, след это учитывает сам.
	public class SaberTrail : MonoBehaviour
	{
		[SerializeField] private Transform baseTransform;
		[SerializeField] private Transform tipTransform;
		[SerializeField] private Material trailMaterial;
		[SerializeField] private float lifetimeSeconds = 0.2f;

		private struct Sample
		{
			public float Time;
			public Vector3 BasePosition;
			public Vector3 TipPosition;
		}

		private readonly List<Sample> _samples = new List<Sample>();
		private readonly List<Vector3> _vertices = new List<Vector3>();
		private readonly List<Color32> _colors = new List<Color32>();
		private readonly List<Vector2> _uvs = new List<Vector2>();
		private readonly List<int> _triangles = new List<int>();
		private Mesh _mesh;

		private void Awake()
		{
			_mesh = new Mesh { name = "SaberTrail" };
			_mesh.MarkDynamic();
		}

		private void OnDisable()
		{
			// Иначе после повторного включения след дотянется до старого положения клинка.
			_samples.Clear();
		}

		private void OnDestroy()
		{
			Destroy(_mesh);
		}

		// LateUpdate — чтобы взять положение после того, как клинок уже повернулся в этом кадре.
		private void LateUpdate()
		{
			RecordSample();
			RemoveOldSamples();
			BuildMesh();

			if (_samples.Count >= 2)
			{
				Graphics.DrawMesh(_mesh, Matrix4x4.identity, trailMaterial, gameObject.layer);
			}
		}

		private void RecordSample()
		{
			_samples.Add(new Sample
			{
				Time = Time.time,
				BasePosition = baseTransform.position,
				TipPosition = tipTransform.position
			});
		}

		private void RemoveOldSamples()
		{
			int expiredCount = 0;
			while (expiredCount < _samples.Count && Time.time - _samples[expiredCount].Time > lifetimeSeconds)
			{
				expiredCount++;
			}

			_samples.RemoveRange(0, expiredCount);
		}

		// Две вершины на запись (основание и кончик), между соседними записями — два треугольника.
		// Альфа вершины — яркость по возрасту: свежая запись 1, самая старая 0, в квадрате — след
		// гаснет мягче. Цвет и общая яркость — в материале.
		private void BuildMesh()
		{
			_vertices.Clear();
			_colors.Clear();
			_uvs.Clear();
			_triangles.Clear();
			_mesh.Clear();

			int count = _samples.Count;
			if (count < 2)
			{
				return;
			}

			for (int i = 0; i < count; i++)
			{
				float age01 = Mathf.Clamp01((Time.time - _samples[i].Time) / lifetimeSeconds);
				float brightness = (1f - age01) * (1f - age01);
				Color32 color = new Color32(255, 255, 255, (byte)(brightness * 255f));

				_vertices.Add(_samples[i].BasePosition);
				_vertices.Add(_samples[i].TipPosition);
				_colors.Add(color);
				_colors.Add(color);
				_uvs.Add(new Vector2(age01, 0f));
				_uvs.Add(new Vector2(age01, 1f));

				if (i < count - 1)
				{
					int first = i * 2;
					_triangles.Add(first);
					_triangles.Add(first + 1);
					_triangles.Add(first + 2);
					_triangles.Add(first + 1);
					_triangles.Add(first + 3);
					_triangles.Add(first + 2);
				}
			}

			_mesh.SetVertices(_vertices);
			_mesh.SetColors(_colors);
			_mesh.SetUVs(0, _uvs);
			_mesh.SetTriangles(_triangles, 0);
			_mesh.RecalculateBounds();
		}
	}
}
