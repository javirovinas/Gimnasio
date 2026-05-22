using System;
using System.Collections.Concurrent;
using System.ComponentModel;
using System.Reflection;

public static class EnumExtensions
{
    // Caché para evitar penalizaciones de rendimiento por Reflection
    private static readonly ConcurrentDictionary<Enum, string> CacheDescripciones = new();

    public static string GetDescription(this Enum valor)
    {
        if (valor == null) return string.Empty;

        // Si ya está en caché, lo devuelve inmediatamente
        return CacheDescripciones.GetOrAdd(valor, v =>
        {
            Type tipo = v.GetType();
            string nombreMembro = v.ToString();
            MemberInfo[] miemInfo = tipo.GetMember(nombreMembro);

            if (miemInfo.Length > 0)
            {
                var atributo = miemInfo[0].GetCustomAttribute<DescriptionAttribute>();
                if (atributo != null)
                {
                    return atributo.Description;
                }
            }

            // Estándar: Si no hay descripción, separa palabras por espacios (ej: "PagoPendiente" -> "Pago Pendiente")
            return System.Text.RegularExpressions.Regex.Replace(nombreMembro, "([a-z])([A-Z])", "$1 $2");
        });
    }
}

