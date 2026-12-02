// SPDX-License-Identifier: GPL-3.0-or-later
// Windows Script Host starts the elevated task before the managed runtime loads.
var shell = WScript.CreateObject("WScript.Shell");
var files = WScript.CreateObject("Scripting.FileSystemObject");
var environment = shell.Environment("Process");
var entries = new Enumerator(environment);
var names = [];
for (; !entries.atEnd(); entries.moveNext()) {
    var entry = String(entries.item());
    var separator = entry.indexOf("=");
    if (separator > 0) names.push(entry.substring(0, separator));
}

for (var index = 0; index < names.length; index++) {
    environment.Remove(names[index]);
}

var system = files.GetParentFolderName(WScript.FullName);
var windows = files.GetParentFolderName(system);
var agent = files.GetParentFolderName(WScript.ScriptFullName);
var programFiles = files.GetParentFolderName(files.GetParentFolderName(agent));
environment.Item("SystemRoot") = windows;
environment.Item("windir") = windows;
environment.Item("SystemDrive") = files.GetDriveName(windows);
environment.Item("ProgramFiles") = programFiles;
environment.Item("ProgramW6432") = programFiles;
environment.Item("PATH") = system + ";" + windows;
environment.Item("DOTNET_EnableDiagnostics") = "0";
shell.CurrentDirectory = agent;
WScript.Quit(shell.Run('"' + files.BuildPath(agent, "AdaptiveOS.Agent.exe") + '"', 1, true));
