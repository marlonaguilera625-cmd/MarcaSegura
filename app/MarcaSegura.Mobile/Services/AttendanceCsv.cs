using System.Globalization;
using System.Text;
using Asistencia.Application;

namespace MarcaSegura.Mobile.Services;

public static class AttendanceCsv
{
    public static byte[] Encode(IEnumerable<AsistenciaDiaria> rows)
    {
        var csv = new StringBuilder("Empleado,Fecha,Entradas,Salidas,Horas trabajadas,Llegadas tardías,Fuera de zona\r\n");
        foreach (var row in rows)
        {
            csv.Append(EscapeEmployee(row.Empleado)).Append(',')
                .Append(row.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append(',')
                .Append(row.Entradas.ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(row.Salidas.ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(row.HorasTrabajadas.ToString("0.##", CultureInfo.InvariantCulture)).Append(',')
                .Append(row.LlegadasTarde.ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(row.FueraDeZona.ToString(CultureInfo.InvariantCulture)).Append("\r\n");
        }

        return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray();
    }

    private static string EscapeEmployee(string value)
    {
        // A quoted field alone does not prevent spreadsheet formula evaluation.
        var meaningful = value.TrimStart();
        if (value.StartsWith('\t') || value.StartsWith('\r') || value.StartsWith('\n') ||
            meaningful.Length > 0 && meaningful[0] is '=' or '+' or '-' or '@' or '＝' or '＋' or '－' or '＠')
            value = "'" + value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}
