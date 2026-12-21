# Virto Commerce Content Module

[![CI status](https://github.com/VirtoCommerce/vc-module-content/workflows/Module%20CI/badge.svg?branch=dev)](https://github.com/VirtoCommerce/vc-module-content/actions?query=workflow%3A"Module+CI") [![Quality gate](https://sonarcloud.io/api/project_badges/measure?project=VirtoCommerce_vc-module-content&metric=alert_status&branch=dev)](https://sonarcloud.io/dashboard?id=VirtoCommerce_vc-module-content) [![Reliability rating](https://sonarcloud.io/api/project_badges/measure?project=VirtoCommerce_vc-module-content&metric=reliability_rating&branch=dev)](https://sonarcloud.io/dashboard?id=VirtoCommerce_vc-module-content) [![Security rating](https://sonarcloud.io/api/project_badges/measure?project=VirtoCommerce_vc-module-content&metric=security_rating&branch=dev)](https://sonarcloud.io/dashboard?id=VirtoCommerce_vc-module-content) [![Sqale rating](https://sonarcloud.io/api/project_badges/measure?project=VirtoCommerce_vc-module-content&metric=sqale_rating&branch=dev)](https://sonarcloud.io/dashboard?id=VirtoCommerce_vc-module-content)

The Virto Commerce Content module is a  Content Management System. The Content module structure consists of Stores and related widgets:

1. Theme
1. Pages
1. Link lists
1. Blogs

![Content Module](docs/media/screen-content-module.png)

## Key features

* Themes Management on UI
* Pages and blogs management on UI
* Link lists management
* Manage documents in markdown format

## Content folders

Content is stored per content type and store under the configured content root:

* `themes`: `Themes/{storeId}/`
* `pages`: `Pages/{storeId}/`
* `blogs`: `Pages/{storeId}/blogs/`

Other content types need a `Content:PathMappings` entry; a content type without a folder is rejected. Store ids and theme names are folder names and cannot contain `.` or `..` segments (store ids cannot contain `/` either). The file system provider keeps every content folder inside its `RootPath`.

The content API answers a content type without a folder with `404 Not Found`, and an invalid store id, theme name or file path with `400 Bad Request`, on every endpoint.

Files read through `GET api/content/{contentType}/{storeId}?relativeUrl=` are returned with `X-Content-Type-Options: nosniff` and `Content-Security-Policy: sandbox`; HTML, SVG and XML files are returned as a download. Editors read them through the API and image previews keep working. Files served directly from the file system content folder (`/cms-content`) get the same headers from the platform.

## Documentation

* [Content module user documentation](https://docs.virtocommerce.org/platform/user-guide/content/overview/)
* [REST API](https://virtostart-demo-admin.govirto.com/docs/index.html?urls.primaryName=VirtoCommerce.Content)
* [View on GitHub](https://github.com/VirtoCommerce/vc-module-content/)

## References

* [Deployment](https://docs.virtocommerce.org/platform/developer-guide/Tutorials-and-How-tos/Tutorials/deploy-module-from-source-code/)
* [Installation](https://docs.virtocommerce.org/platform/user-guide/modules-installation/)
* [Home](https://virtocommerce.com)
* [Community](https://www.virtocommerce.org)
* [Download latest release](https://github.com/VirtoCommerce/vc-module-content/releases/latest)

## License

Copyright (c) Virto Solutions LTD.  All rights reserved.

Licensed under the Virto Commerce Open Software License (the "License"); you
may not use this file except in compliance with the License. You may
obtain a copy of the License at

http://virtocommerce.com/opensourcelicense

Unless required by applicable law or agreed to in writing, software
distributed under the License is distributed on an "AS IS" BASIS,
WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or
implied.
