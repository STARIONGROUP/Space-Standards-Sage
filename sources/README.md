# sources/

The files a user obtained from a standards body, unprocessed, **one folder per body and edition**.

Nothing in those folders is ever committed. The standards are copyrighted, and each user obtains them under the licence agreement of the body that publishes them. `.gitignore` excludes every folder here, and every `.xlsx`, `.docx` and `.pdf` file anywhere in the repository.

```
sources/
└── ecss/ecss-2026-02-03/    the EARM workbook and the Word files    (git-ignored)
```

The folder is used only when the repository root serves as the home folder. An installed Standards Sage keeps its sources in `STANDARDS_SAGE_HOME`; see section 5.1 of [the design](../docs/design.md).
