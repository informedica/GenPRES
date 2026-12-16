// The client's views are Fable code and do not run in FSI. This loads the client's pure core,
// which the views call. Build first (dotnet run build) so that the DLL of the shared contract is there.
#I __SOURCE_DIRECTORY__

#load "../../Informedica.GenPRES.Client.Core/Scripts/load.fsx"
