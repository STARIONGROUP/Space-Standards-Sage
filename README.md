# Standards-Sage

[![Quality Gate Status](https://sonarcloud.io/api/project_badges/measure?project=STARIONGROUP_Space-Standards-Sage&metric=alert_status)](https://sonarcloud.io/summary/new_code?id=STARIONGROUP_Space-Standards-Sage)
[![Coverage](https://sonarcloud.io/api/project_badges/measure?project=STARIONGROUP_Space-Standards-Sage&metric=coverage)](https://sonarcloud.io/summary/new_code?id=STARIONGROUP_Space-Standards-Sage)
[![Maintainability Rating](https://sonarcloud.io/api/project_badges/measure?project=STARIONGROUP_Space-Standards-Sage&metric=sqale_rating)](https://sonarcloud.io/summary/new_code?id=STARIONGROUP_Space-Standards-Sage)

Standards Sage is an assistant that gives cited answers on engineering standards, starting with the space domain and ECSS. It provides a local knowledge base served to AI clients over MCP.

# Software Bill of Materials (SBOM) and Provenance

As part of our commitment to security, transparency, and traceability the docker images and nuget packaves Software Bill of Materials (SBOM), the docker containers also contain Provenance information. These are automatically generated during the build process, providing detailed insights into the components, their licenses, versions, and the integrity of the nugets and docker images. What is Included:

## SBOM (Software Bill of Materials):

  - A comprehensive list of all open-source and third-party components included in the Docker images and nugets.
  - Tracks software dependencies, licenses, and versions.
  - Helps with vulnerability management by allowing users to quickly identify potential risks tied to specific components.

## Provenance:

  - A record of the image's origin and build process, providing traceability and assurance regarding the integrity of the image.
  - This ensures that the image was built using the declared sources and under the specified conditions, helping verify its authenticity and consistency.

## Why SBOM and Provenance?

  - Improved Transparency: Provides full visibility into the open-source and third-party components included in the image.
  - Security Assurance: Enables easier tracking of vulnerabilities associated with specific components, promoting proactive security measures.
  - Compliance: Ensures adherence to licensing requirements and simplifies audits of dependencies and build processes.
  - Image Integrity: Provenance guarantees that the image is built as expected, without unauthorized modifications.

# Licence and affiliation

The code is licensed under the Apache License, Version 2.0; see [LICENSE](LICENSE). Copyright 2026 Starion Group S.A.

Standards Sage is an independent project of Starion Group S.A. It is not a product of, endorsed by, or affiliated with the European Cooperation for Space Standardization (ECSS) or the European Space Agency (ESA).

ECSS standards are copyright of the European Space Agency for the members of ECSS. Standards Sage does not contain or distribute them. Each user obtains the standards from ecss.nl and accepts the ECSS licence agreement.
