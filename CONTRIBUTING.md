# Contributing to Forma

Forma takes fix and feature pull requests against `dev`, from a branch named `fix/<name>` for a correction of behavior
that's wrong and `feature/<name>` for every other change.

1. Branch from `dev`: `git switch --create feature/my-change origin/dev`.
2. Run `./build.ps1 Fast` while you work, and before you open the pull request the gates
   [the verification design](docs/proposals/verification-design.md#gates) sets for your change.
3. Open the pull request [against `dev`](https://github.com/FormaUI/Forma/compare/dev...). The fast gate is its
   required check. It lands by fast-forward: the branch is rebased onto `dev` and `dev` advances to it, so every
   commit keeps its signature and `dev`'s history stays linear.

Every commit on `dev`, `candidate` and `main` carries a verified signature. `main` holds the latest release, and only
the maintainer's release command moves it, to the exact commit of a tested candidate, so a pull request goes into `dev`.

[Dev-Workflows](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.10/README.md) sets out the rules every FormaUI project follows for its branches, commits and
releases, [the repository's structure](docs/repository-structure.md) the build and the checks, and
[the verification design](docs/proposals/verification-design.md#branches-and-releases) when each check runs.
