# jtq

`jtq` is a command line tool that queries and transforms JSON with [JSONata](https://docs.jsonata.org/).
It works like [jq](https://jqlang.org/), with JSONata expressions in place of jq's language.

```bash
curl -s https://example.com/orders | jtq -r --stream-items 'orders[total > 100].customer.name' | sort
```

It is a .NET tool built on [Jsonata.Net.Native](https://github.com/mikhail-barg/jsonata.net.native).

## Install

Requires the .NET SDK, version 10 or later.

```bash
dotnet tool install -g jtq
```

## Use

```text
jtq [options] <expression> [file...]
jtq [options] -f <expression-file> [file...]
```

`jtq` reads JSON from the files, or from stdin when no file is given. The input can hold several JSON values,
such as JSON Lines. The expression runs once per value, and each result prints as soon as its value is complete, so
`jtq` works on a live stream.

Results print exactly as the engine formats them, so `jtq` also shows the engine's own quirks. For example,
Jsonata.Net.Native 3.1.0 prints `-1.23456789` as `-1.234568e+0`, and it does not escape control characters such as
U+0001 inside strings.

Put expressions in single quotes, because JSONata uses `$` and the shell would expand it inside double quotes.

| Option | |
|---|---|
| `-n`, `--null-input` | Reads no input and runs the expression once against `null` |
| `-s`, `--slurp` | Collects every input value into one array and runs the expression once |
| `-c`, `--compact-output` | Prints each result on one line |
| `-r`, `--raw-output` | Prints string results without quotes or escaping |
| `--stream-items` | Prints each item of an array result as its own value, one level deep |
| `-e`, `--exit-status` | Sets the exit code from the last result |
| `-f`, `--from-file <file>` | Reads the expression from a file. Every positional argument is then an input file |
| `--arg <name> <value>` | Sets `$name` to a string. Can be repeated |
| `--argjson <name> <json>` | Sets `$name` to a JSON value. Can be repeated |
| `-h`, `--help` | Prints the usage |
| `-V`, `--version` | Prints the version |

Short options combine, as in `jtq -rc`. Put `--` before an expression that starts with a dash.

A variable takes the place of a built-in function with the same name. For example, `$sum(...)` stops working after
`--arg sum 1`.

### Exit codes

| Code | |
|---|---|
| 0 | Success |
| 1 | With `-e`, the last result was `false` or `null` |
| 2 | Incorrect usage, an unreadable file, or invalid JSON |
| 3 | The expression has a syntax error |
| 4 | With `-e`, nothing was printed |
| 5 | The expression failed on at least one input value. `jtq` still runs it on the values after that one |

## Coming from jq

| jq | jtq |
|---|---|
| `jq .` | `jtq '$'` |
| `jq '.items[0].id'` | `jtq 'items[0].id'` |
| `jq '.items[].id'` | `jtq --stream-items 'items.id'` |
| `jq '[.items[].id]'` | `jtq '[items.id]'` |
| `jq '.items \| length'` | `jtq '$count(items)'` |
| `jq '.items[] \| select(.total > 100)'` | `jtq --stream-items 'items[total > 100]'` |
| `jq '.items \| map(.total) \| add'` | `jtq '$sum(items.total)'` |
| `jq '.items \| map({id})'` | `jtq '[items.{"id": id}]'` |
| `jq '.items \| sort_by(.total)'` | `jtq '[items^(total)]'` |
| `jq '.name \| ascii_upcase'` | `jtq 'name ~> $uppercase'` |
| `jq '.name // "none"'` | `jtq 'name ?: "none"'` |

Some differences to know about:

- **Chaining uses `~>`.** In JSONata, `|` belongs to the
  [transform operator](https://docs.jsonata.org/other-operators).
- **A single match is not an array.** `items.id` returns `1` rather than `[1]` when there is only one item. Wrap it in
  brackets to always get an array, as in `[items.id]`.
- **A missing value prints nothing.** jq prints `null` for a field that does not exist. The same goes for `$sum` when
  there are no items.
- **`?:` replaces more than `//` does.** It also replaces `0`, an empty string, and an empty array.
- **Number and date formats are .NET ones.** Write `$fromMillis(0, "yyyy-MM-dd")`, not the `[Y0001]-[M01]-[D01]` style
  from the JSONata documentation.

Input must be strict JSON in UTF-8, nested no more than 256 levels deep.

## Develop

```bash
dotnet build Jtq.slnx
```

```bash
dotnet test Jtq.slnx
```

```bash
echo '{"a":1}' | dotnet run --project Jtq -- a
```

To try a packed build as a tool, pack it on Windows, which can compile for every platform:

```bash
dotnet pack Jtq -c Release -o packages-out
```

```bash
dotnet tool update -g jtq --source packages-out --allow-downgrade
```

## Release

Merging a pull request into `main` releases the next patch version if it changes `Jtq/`, this README, or the third-party
notices. For a bigger step, add the label `minor` or `major` to the pull request before merging it.
[version.yml](https://github.com/nathan-coleman/jtq/blob/main/.github/workflows/version.yml) tags the merge and starts
[publish.yml](https://github.com/nathan-coleman/jtq/blob/main/.github/workflows/publish.yml), which tests the tag, packs
`jtq` at that version, and pushes it to nuget.org. Each release is a main `jtq` package and one package per platform,
such as `jtq.linux-x64`. The platform packages are unlisted, so a search on nuget.org shows only `jtq`.

For a pre-release, push a tag such as `v1.2.3-pre1` by hand on a commit that is on `main`.

The workflow signs in with [trusted publishing](https://learn.microsoft.com/en-us/nuget/nuget-org/trusted-publishing).
It needs a policy on nuget.org for this repository and `publish.yml` that allows pushing and unlisting packages, and a
`NUGET_USER` repository secret that holds the nuget.org profile name.

## License

[MIT](https://github.com/nathan-coleman/jtq/blob/main/LICENSE). The engine's license is in
[THIRD-PARTY-NOTICES.txt](https://github.com/nathan-coleman/jtq/blob/main/THIRD-PARTY-NOTICES.txt).
