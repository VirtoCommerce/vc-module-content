using System;
using System.IO;
using Microsoft.Extensions.Options;
using VirtoCommerce.AssetsModule.Core.Services;
using VirtoCommerce.ContentModule.Core.Services;
using VirtoCommerce.Platform.Core.Events;
using VirtoCommerce.ContentModule.Core.Exceptions;
using VirtoCommerce.Platform.Core.Extensions;

namespace VirtoCommerce.ContentModule.FileSystem
{
    public class FileSystemContentBlobStorageProviderFactory : IBlobContentStorageProviderFactory
    {
        private readonly FileSystemContentBlobOptions _options;
        private readonly IFileExtensionService _fileExtensionService;
        private readonly IEventPublisher _eventPublisher;


        public FileSystemContentBlobStorageProviderFactory(IOptions<FileSystemContentBlobOptions> options, IFileExtensionService fileExtensionService, IEventPublisher eventPublisher)
        {
            _options = options.Value;
            _fileExtensionService = fileExtensionService;
            _eventPublisher = eventPublisher;
        }

        public IBlobContentStorageProvider CreateProvider(string basePath)
        {
            var clonedOptions = _options.Clone() as FileSystemContentBlobOptions;

            var storagePath = GetStoragePath(clonedOptions.RootPath, basePath);
            //Use content api/content as public url by default             
            var publicPath = $"~/api/content/{basePath}?relativeUrl=";
            if (!string.IsNullOrEmpty(clonedOptions.PublicUrl))
            {
                publicPath = UrlHelperExtensions.Combine(clonedOptions.PublicUrl, basePath);
            }
            clonedOptions.RootPath = storagePath;
            clonedOptions.PublicUrl = publicPath;
            //Do not export default theme (Themes/default) its will distributed with code
            return new FileSystemContentBlobStorageProvider(new OptionsWrapper<FileSystemContentBlobOptions>(clonedOptions), _fileExtensionService, _eventPublisher);
        }

        /// <summary>
        /// The storage folder of a base path, which is relative to the content root. A leading separator would make
        /// Path.Combine drop the root (on Linux "/" is the file system root), so it is trimmed, and the result must stay
        /// inside the content root.
        /// </summary>
        private static string GetStoragePath(string rootPath, string basePath)
        {
            var root = Path.GetFullPath(rootPath).TrimEnd(Path.DirectorySeparatorChar);
            var relativePath = (basePath ?? string.Empty)
                .Replace('/', Path.DirectorySeparatorChar)
                .Replace('\\', Path.DirectorySeparatorChar)
                .TrimStart(Path.DirectorySeparatorChar);
            var storagePath = Path.GetFullPath(Path.Combine(root, relativePath));

            if (!string.Equals(storagePath.TrimEnd(Path.DirectorySeparatorChar), root, PathComparison) &&
                !storagePath.StartsWith(root + Path.DirectorySeparatorChar, PathComparison))
            {
                throw new ContentPathException($"Invalid content path '{basePath}'.");
            }

            return storagePath;
        }

        private static StringComparison PathComparison =>
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
    }
}
