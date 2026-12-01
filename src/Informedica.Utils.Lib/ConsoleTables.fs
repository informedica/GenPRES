namespace Informedica.Utils.Lib


/// Creates a console table from a sequence of rows and writes the table to the console or to Markdown text.
module ConsoleTables =

    open ConsoleTables

    let from<'T> rows = ConsoleTable.From<'T>(rows)


    let write format (table: ConsoleTable) = table.Write format


    let toMarkDownString (table: ConsoleTable) = table.ToMarkDownString()
