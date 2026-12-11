namespace RengaStdlEditor.Services;

/// <summary>
/// Выбор папки для экспорта. Реализация с диалогом живёт отдельно от сервиса записи файлов.
/// </summary>
public interface IFolderPicker
{
    Task<string?> PickFolderAsync();
}
