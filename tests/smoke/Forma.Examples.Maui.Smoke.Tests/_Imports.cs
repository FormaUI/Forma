global using System;
global using System.Threading.Tasks;

global using Microsoft.Playwright;

global using Xunit;

// The checks share the one device and each starts and stops the example on it, so they run one at a time.
[assembly: Xunit.v3.Parallelization(Mode = Xunit.Sdk.ParallelMode.None)]
