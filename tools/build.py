"""Build and test on a separate output tree. No installation, publishing or server launch."""
from pathlib import Path
import argparse
import os
import subprocess
import sys

ROOT=Path(__file__).resolve().parents[1]
CLIENT={
    "Combat":"mods/Saga.Combat/Saga.Combat.csproj",
    "KeepOpen":"mods/Saga.KeepOpen/Saga.KeepOpen.csproj"
}
SERVER={
    "Patcher":"mods/Saga.ServerMemory/Patcher/Saga.ServerMemory.Patcher.csproj",
    "ServerMemory":"mods/Saga.ServerMemory/Plugin/Saga.ServerMemory.csproj"
}


def run(argv,env):
    subprocess.run(argv,check=True,cwd=ROOT,env=env)


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--client",default=os.getenv("VALHEIM_DIR"),help="Directory containing valheim_Data")
    parser.add_argument("--server",default=os.getenv("VALHEIM_SERVER_DIR"),help="Directory containing valheim_server_Data")
    parser.add_argument("--loader",default=os.getenv("VALHEIM_LOADER"),help="Server BepInEx/core directory if separate")
    parser.add_argument("--out",type=Path,default=ROOT/"build")
    parser.add_argument("--only",choices=["KeepOpen","Combat","ServerMemory","all"],default="all")
    parser.add_argument("--test",action="store_true",help="Run the corresponding offline test suites")
    parser.add_argument("--nuget-source",help="Optional offline NuGet source")
    args=parser.parse_args()
    client=args.only in ("all",*CLIENT)
    server=args.only in ("all","ServerMemory")
    if client and not args.client:
        parser.error("Pass --client or set VALHEIM_DIR")
    if server and not args.server:
        parser.error("Pass --server or set VALHEIM_SERVER_DIR")
    out=args.out.resolve()
    paths=[]
    if client:
        game=Path(args.client).resolve()
        paths.append(game)
        if not (game/"valheim_Data/Managed/assembly_valheim.dll").is_file():parser.error("Client assemblies missing")
        if args.only!="KeepOpen" and not (game/"BepInEx/plugins/Jotunn/Jotunn.dll").is_file():
            parser.error("Expected BepInEx/plugins/Jotunn/Jotunn.dll in --client")
    if server:
        serverdir=Path(args.server).resolve()
        loader=Path(args.loader).resolve() if args.loader else serverdir/"BepInEx/core"
        paths.extend([serverdir,loader])
        if not (serverdir/"valheim_server_Data/Managed/assembly_valheim.dll").is_file():parser.error("Server assemblies missing")
        if not (loader/"Mono.Cecil.dll").is_file():parser.error("Server BepInEx/core is missing. Pass --loader if stored separately")
    if any(out==base or out.is_relative_to(base) for base in paths):
        parser.error("The output must be outside every game/server installation")
    env=os.environ.copy()
    env.setdefault("DOTNET_CLI_TELEMETRY_OPTOUT","1")
    env["PYTHONDONTWRITEBYTECODE"]="1"
    opts=["-c","Release","--artifacts-path",str(out/"artifacts"),"-p:DebugType=none","-p:DebugSymbols=false","-m:2"]
    if args.nuget_source:opts+=["-p:RestoreSources="+str(Path(args.nuget_source).resolve()),"-p:NuGetAudit=false"]
    if client:opts.append("-p:ValheimDir="+str(game))
    if server:opts.extend(["-p:ServerDir="+str(serverdir),"-p:Loader="+str(loader)])
    for name,p in {**CLIENT,**SERVER}.items():
        if args.only not in ("all",name) and not (name=="Patcher" and args.only=="ServerMemory"):continue
        run(["dotnet","build",p,*opts,"-o",str(out/"compiled"/name)],env)
    if args.test:
        for name in ("Combat","ServerMemory"):
            if args.only not in ("all",name):continue
            proj="mods/Saga.ServerMemory/tests/ServerMemory.Tests.csproj" if name=="ServerMemory" else f"mods/Saga.{name}/Saga.{name}.Tests/Saga.{name}.Tests.csproj"
            run(["dotnet","test",proj,*opts,"--results-directory",str(out/"tests"),"--logger",f"trx;LogFileName={name}.trx"],env)
        if server:run([sys.executable,"-B","-m","unittest","discover","-s","tools/saga-server-bundles","-v"],env)
        if client:
            check=ROOT/"tools/CheckHooks/CheckHooks.csproj"
            hook_opts=["-c","Release","--artifacts-path",str(out/"hooks"),"-p:Loader="+str(game/"BepInEx/core")]
            if args.nuget_source:hook_opts+=["-p:RestoreSources="+str(Path(args.nuget_source).resolve()),"-p:NuGetAudit=false"]
            run(["dotnet","build",str(check),*hook_opts,"-o",str(out/"checks")],env)
            run(["dotnet",str(out/"checks/CheckHooks.dll"),str(game/"valheim_Data/Managed/assembly_valheim.dll"),args.only],env)
    print("Binaries are in",out/"compiled")


if __name__=="__main__":
    main()
