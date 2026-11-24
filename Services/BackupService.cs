using Microsoft.Data.Sqlite;
using WarehouseModule.Data;

namespace WarehouseModule.Services;

public class BackupService
{
    public void CreateBackup(string destinationPath)
    {
        SqliteConnection.ClearAllPools();
        File.Copy(DatabaseHelper.DbPath, destinationPath, overwrite: true);
    }

    public void RestoreBackup(string sourcePath)
    {
        if (!File.Exists(sourcePath))
            throw new FileNotFoundException("Файл резервной копии не найден.", sourcePath);

        SqliteConnection.ClearAllPools();
        File.Copy(sourcePath, DatabaseHelper.DbPath, overwrite: true);
    }
}