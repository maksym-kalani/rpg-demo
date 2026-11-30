{
  pkgs,
  lib,
  config,
  ...
}:
let
  new-migration = pkgs.writeShellScriptBin "new-migration" ''
    set -e

    if [ -z "$1" ]; then
      echo "Usage: new-migration <MigrationName>"
      exit 1
    fi

    dotnet ef migrations add "$1" \
      --project src/Unrolld.Data \
      --startup-project src/Unrolld.Api
  '';
in
{
  # https://devenv.sh/packages/
  packages = [ 
    new-migration
    pkgs.nodejs
  ];

  # https://devenv.sh/languages/
  languages.dotnet = {
    enable = true;
    package = pkgs.dotnet-sdk_10;
  };

  # https://devenv.sh/services/
  services.postgres = {
    enable = true;
    package = pkgs.postgresql_16;
    listen_addresses = "127.0.0.1";
    port = 5432;

    initialDatabases = [
      { name = "app"; }
    ];

    initialScript = ''
      CREATE USER api WITH PASSWORD 'devpassword';
      GRANT ALL PRIVILEGES ON DATABASE app TO api;
      \c app
      GRANT ALL ON SCHEMA public TO api;
    '';
  };

  env = {
    ASPNETCORE_ENVIRONMENT = "Development";
    ConnectionStrings__DefaultConnection =
      "Host=localhost;Port=5432;Database=app;Username=api;Password=devpassword";
  };
  
  enterShell = ''
    dotnet tool restore
  '';

  # See full reference at https://devenv.sh/reference/options/
}
