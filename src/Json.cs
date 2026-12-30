using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Aureola;

/// Como se leen y se guardan los archivos propios, resuelto al compilar: al abrir la app no hay que averiguarlo cada vez.
[JsonSerializable(typeof(Ajustes))] [JsonSerializable(typeof(Biblioteca.Todo), TypeInfoPropertyName = "BibliotecaTodo")] [JsonSerializable(typeof(Historial.Todo), TypeInfoPropertyName = "HistorialTodo")] [JsonSerializable(typeof(List<Vecinas.Vez>))] [JsonSerializable(typeof(Dictionary<string, Pista>))]
partial class Hecho : JsonSerializerContext { public static readonly Hecho Bonito = new(new JsonSerializerOptions { WriteIndented = true }); }
