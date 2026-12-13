using System.Data;
using Microsoft.Data.SqlClient;

namespace SpaceBook.Data;

public sealed class ReportRepository
{
    /// <summary>
    /// Отчёт «Занятость помещений по периодам».
    /// Данные приходят из хранимой процедуры dbo.sp_Report_Occupancy
    /// через SqlDataAdapter в DataTable — таблицу отчёта можно сразу
    /// привязать к DataGrid и выгрузить в CSV.
    /// </summary>
    public async Task<DataTable> GetOccupancyAsync(
        DateTime from,
        DateTime to,
        int? buildingId = null,
        CancellationToken ct = default)
    {
        await using var connection = await Db.OpenAsync(ct);
        await using var command = new SqlCommand("dbo.sp_Report_Occupancy", connection)
        {
            CommandType = CommandType.StoredProcedure
        };
        command.Parameters.Add(Db.Param("@date_from", from.Date));
        command.Parameters.Add(Db.Param("@date_to", to.Date));
        command.Parameters.Add(Db.Param("@building_id", buildingId));

        using var adapter = new SqlDataAdapter(command);
        var table = new DataTable("Occupancy");

        try
        {
            // Fill синхронный, поэтому выносим в фон, чтобы не блокировать UI.
            await Task.Run(() => adapter.Fill(table), ct);
        }
        catch (SqlException ex)
        {
            throw SqlErrors.Translate(ex);
        }

        return table;
    }
}
