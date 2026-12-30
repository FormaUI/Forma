# Forma.Framework.Browser.Blazor.Server

What the DOM watcher and engine need from an Interactive Server host: when a circuit's connection to
the browser is restored, every observation its components hold is measured afresh and delivered
again in one call, so a state the browser sent while the connection was down still reaches its
component, and every text field whose text the circuit holds at another revision sends its whole
text, so an edit lost while the connection was down is replaced. Nothing is called on the circuit's
first connection, before anything has been observed or edited.

The package comes with `formaui-net.Blazor.Server`, and `AddFormaServerIntegration` registers it through
`AddFormaBrowserServerIntegration`, which also registers the browser services of
`Forma.Framework.Browser.Interop`. A watcher made with no registered bridge is outside its reach and
recovers through its observations' `RefreshAsync`.

## License

Apache License 2.0, under the repository's [`LICENSE`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/LICENSE).
