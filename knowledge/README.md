# knowledge/

The knowledge base generated from [`sources/`](../sources/README.md), **one folder per body and edition**.

Nothing in those folders is ever committed: they hold the text of the standards. The same goes for `editions.json`, which records what is installed on this machine. Only this README and the JSON schemas of the generated files belong in the repository.

Do not edit a generated file by hand. Change the generator in `tools/knowledge-gen` and generate again.

The folder is used only when the repository root serves as the home folder. An installed Standards Sage keeps its knowledge in `STANDARDS_SAGE_HOME`; see section 5.1 of [the design](../docs/design.md).
