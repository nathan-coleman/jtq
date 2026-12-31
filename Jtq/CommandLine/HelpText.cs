namespace Jtq.CommandLine;

internal static class HelpText
{
    public const string Usage =
        """
        jtq queries and transforms JSON with JSONata.

        Usage:
          jtq [options] <expression> [file...]
          jtq [options] -f <expression-file> [file...]

        Reads JSON from the files, or from stdin when no file is given, and runs the
        expression once for each JSON value.

        Options:
          -n, --null-input         Read no input and run the expression once against null
          -s, --slurp              Collect every input value into one array and run once
          -c, --compact-output     Print each result on one line
          -r, --raw-output         Print string results without quotes or escaping
              --stream-items       Print each item of an array result as its own value
          -e, --exit-status        Exit with 1 if the last result is false or null, or
                                   with 4 if nothing was printed
          -f, --from-file <file>   Read the expression from a file
              --arg <name> <value>     Set $name to a string
              --argjson <name> <json>  Set $name to a JSON value
          -h, --help               Print this help
          -V, --version            Print the version

        Exit codes:
          0  Success
          1  With -e, the last result was false or null
          2  Incorrect usage, an unreadable file, or invalid JSON
          3  The expression has a syntax error
          4  With -e, nothing was printed
          5  The expression failed on at least one input value

        Examples:
          jtq '$' orders.json
          curl -s https://example.com/orders | jtq 'orders[total > 100].id'
          jtq -r --stream-items 'orders.customer.name' orders.json | sort
          jtq --arg status open 'orders[status = $status]' orders.json

        """;
}
