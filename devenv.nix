{
  pkgs,
  lib,
  config,
  ...
}:
let
  # "Trust anything" signature policy for rootless podman, generated from nix
  # so nothing has to live in $HOME/.config/containers or /etc/containers.
  policyJson = pkgs.writeText "policy.json" ''
    {"default":[{"type":"insecureAcceptAnything"}],"transports":{"docker-daemon":{"":[{"type":"insecureAcceptAnything"}]}}}
  '';

  # Engine-side config used by `podman system service` (the Rider-facing socket).
  podmanContainersConf = pkgs.writeText "containers.conf" ''
    [engine]
    signature_policy = "${policyJson}"
  '';

  # `podman build|pull|push` don't read engine.signature_policy from containers.conf
  # (buildah/containers-image looks up $XDG_CONFIG_HOME/containers/policy.json or
  # /etc/containers/policy.json). Wrap podman to inject --signature-policy for
  # those subcommands so everything stays project-local and reproducible.
  podmanWrapped = pkgs.symlinkJoin {
    name = "podman-wrapped";
    paths = [ pkgs.podman ];
    nativeBuildInputs = [ pkgs.makeWrapper ];
    postBuild = ''
      rm $out/bin/podman
      makeWrapper ${pkgs.podman}/bin/podman $out/bin/podman \
        --run '
          case "''${1:-}" in
            build|pull|push|manifest)
              sub="$1"; shift
              exec ${pkgs.podman}/bin/podman "$sub" --signature-policy ${policyJson} "$@"
              ;;
          esac
        '
    '';
  };
in
{
  # https://devenv.sh/packages/
  packages = [ podmanWrapped ];

  # Rootless Podman socket — lets Rider's "Docker" integration talk to Podman
  # over a Unix socket without needing a system-level Docker daemon.
  processes.podman-socket.exec =
    "sh -c 'mkdir -p $XDG_RUNTIME_DIR/podman && ${pkgs.podman}/bin/podman system service --time=0 unix://$XDG_RUNTIME_DIR/podman/podman.sock'";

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
    CONTAINERS_CONF = "${podmanContainersConf}";
  };

  # $XDG_RUNTIME_DIR is only known at shell-enter time, so DOCKER_HOST is
  # exported here rather than in the static `env` block above. Rider's Docker
  # integration picks it up automatically when the IDE inherits this shell
  # (e.g. via direnv).
  enterShell = ''
    export DOCKER_HOST="unix://$XDG_RUNTIME_DIR/podman/podman.sock"
  '';

  # See full reference at https://devenv.sh/reference/options/
}