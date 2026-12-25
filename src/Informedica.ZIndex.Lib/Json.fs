namespace Informedica.ZIndex.Lib


/// Serializes a value to JSON text and back, and writes, checks, reads and deletes the JSON cache files.
module Json =

    open System.IO
    open Newtonsoft.Json
    open Newtonsoft.Json.Serialization

    open Informedica.Utils.Lib
    open Informedica.Utils.Lib.ConsoleWriter.NewLineNoTime


    /// Requires every field of a record to be present in the JSON text. The value of a field can be null.
    type RequiredFieldsResolver() =
        inherit DefaultContractResolver()

        override _.CreateProperty(memberInfo, serialization) =
            let property = base.CreateProperty(memberInfo, serialization)
            property.Required <- Required.AllowNull
            property


    /// <summary>
    /// Serializes an object to a JSON string
    /// </summary>
    /// <param name="x">The object to serialize</param>
    let serialize x = JsonConvert.SerializeObject(x)


    /// <summary>
    /// Deserializes a JSON string to an object
    /// </summary>
    /// <param name="s">The JSON string to deserialize</param>
    let deSerialize<'T> (s: string) = JsonConvert.DeserializeObject<'T>(s)


    /// <summary>
    /// Serialize an object to a JSON string
    /// and write it to a file
    /// </summary>
    /// <param name="p">The path to the file</param>
    /// <param name="o">The object to serialize</param>
    let cache p o = o |> serialize |> File.writeTextToFile p


    /// <summary>
    /// Clear the cache files for either a product
    /// or a demo version of the cache.
    /// </summary>
    /// <param name="useDemo">Whether to clear the demo cache files</param>
    let clearCache useDemo =
        File.Delete(FilePath.groupCache useDemo)
        File.Delete(FilePath.substanceCache useDemo)
        File.Delete(FilePath.productCache useDemo)
        File.Delete(FilePath.ruleCache useDemo)


    /// Checks that the file at path is a complete JSON array with at least one record and that every record can be
    /// read as a 'T with all its fields. Returns the reason when it is not. Reads one record at a time, because a
    /// cache file can be larger than 100 MB.
    let checkCache<'T> (path: string) =
        use text = new StreamReader(path)
        use reader = new JsonTextReader(text)

        let serializer =
            JsonSerializerSettings(ContractResolver = RequiredFieldsResolver())
            |> JsonSerializer.Create

        let rec checkRecords count =
            if not (reader.Read()) then
                Error "The file is incomplete."
            else
                match reader.TokenType with
                | JsonToken.StartObject ->
                    serializer.Deserialize<'T> reader |> ignore
                    checkRecords (count + 1)
                | JsonToken.EndArray when count = 0 -> Error "The file has no records."
                | JsonToken.EndArray ->
                    // Raises an exception when there is more text after the array. A comment is allowed, as in getCache.
                    while reader.Read() do
                        ()

                    Ok()
                | _ -> Error "The file is not a JSON array of objects."

        try
            if reader.Read() && reader.TokenType = JsonToken.StartArray then
                checkRecords 0
            else
                Error "The file is not a JSON array of objects."
        with :? JsonException as e ->
            Error $"The file cannot be read: %s{e.Message}"


    /// <summary>
    /// Read a cache file and deserialize it to an object
    /// </summary>
    /// <param name="p">The path to the file</param>
    let getCache<'T> p =
        writeInfoMessage $"Reading cache: %s{p}"

        File.readAllLines p |> String.concat "" |> deSerialize<'T>
