using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
#if NATIVE_AOT
using System.Data.Odbc;
using Microsoft.Win32;
#else
using System.Data.OleDb;
#endif
using System.Threading.Tasks;
using D8_Demo.Models;
using MsBox.Avalonia;

namespace D8_Demo.Tool;

public class Mdb
{
#if NATIVE_AOT
    private const string AccessDriver = "Microsoft Access Driver (*.mdb, *.accdb)";
#else
    private const string Provider = "Microsoft.ACE.OLEDB.12.0";
#endif

    public static bool IsEngineInstalled()
    {
#if NATIVE_AOT
        using var drivers = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\ODBC\ODBCINST.INI\ODBC Drivers");
        return string.Equals(drivers?.GetValue(AccessDriver) as string, "Installed", StringComparison.OrdinalIgnoreCase);
#else
        using var providers = OleDbEnumerator.GetRootEnumerator();
        while (providers.Read())
        {
            if (string.Equals(providers["SOURCES_NAME"] as string, Provider, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
#endif
    }

    private static DbConnection CreateConnection(string filePath)
    {
#if NATIVE_AOT
        var settings = new OdbcConnectionStringBuilder { Driver = AccessDriver, ["DBQ"] = filePath };
        return new OdbcConnection(settings.ConnectionString);
#else
        var settings = new OleDbConnectionStringBuilder { Provider = Provider, DataSource = filePath };
        return new OleDbConnection(settings.ConnectionString);
#endif
    }

    public void SaveCards(string filePath, IReadOnlyList<Card> cards)
    {
        using var connection = CreateConnection(filePath);
        connection.Open();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "DELETE FROM kahao";
        command.ExecuteNonQuery();

        command.CommandText = "INSERT INTO kahao (SN, ATS, UID16, UID16_, UID10, UID10_, [Time]) VALUES (?, ?, ?, ?, ?, ?, ?)";
        for (var index = 0; index < 7; index++)
        {
            var parameter = command.CreateParameter();
            parameter.DbType = index == 6 ? DbType.DateTime : DbType.String;
            command.Parameters.Add(parameter);
        }

        foreach (var card in cards)
        {
            command.Parameters[0].Value = card.SN ?? "";
            command.Parameters[1].Value = card.ATS ?? "";
            command.Parameters[2].Value = card.UID16 ?? "";
            command.Parameters[3].Value = card.UID16_ ?? "";
            command.Parameters[4].Value = card.UID10 ?? "";
            command.Parameters[5].Value = card.UID10_ ?? "";
            command.Parameters[6].Value = card.Time;
            command.ExecuteNonQuery();
        }

        transaction.Commit();
    }

    //执行查找并将数据返回
    public List<string> Select(string filePath, string sql)
    {
        using (var connection = CreateConnection(filePath))
        {
            try
            {
                connection.Open();
                using var command = connection.CreateCommand();
                command.CommandText = sql;
                var reader = command.ExecuteReader();

                if (reader.FieldCount == 0) return null;
                //将结果封装到List<string>集合中
                List<string> result = new List<string>();
                while (reader.Read())
                    for (var i = 0; i < reader.FieldCount; i++)
                        result.Add(reader[i].ToString() ?? throw new InvalidOperationException());

                return result;
            }
            catch (Exception ex)
            {
                throw new Exception(ex.Message);
            }
        }
    }

    //执行sql语句不返回数据，可以支持增删改
    public async Task<bool> Execute(string filePath, string sql)
    {
        using (var connection = CreateConnection(filePath))
        {
            try
            {
                connection.Open();
                using var command = connection.CreateCommand();
                command.CommandText = sql;
                var result = command.ExecuteNonQuery();
                if (result == 0) return false;
            }
            catch (Exception ex)
            {
                await MessageBoxManager.GetMessageBoxStandard("异常", ex.Message).ShowAsync();
                throw new Exception(ex.Message);
            }
        }

        return true;
    }
}
