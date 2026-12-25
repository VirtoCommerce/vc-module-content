angular.module('virtoCommerce.contentModule')
    .controller('virtoCommerce.contentModule.pageDetailController', ['$rootScope',
        '$scope',
        'platformWebApp.validators',
        'platformWebApp.dialogService',
        'virtoCommerce.contentModule.contentApi',
        'platformWebApp.bladeNavigationService',
        'platformWebApp.dynamicProperties.api',
        'platformWebApp.settings',
        'FileUploader',
        'platformWebApp.dynamicProperties.dictionaryItemsApi',
        'platformWebApp.i18n',
        'virtoCommerce.searchModule.searchIndexation',
        'moment',
        'virtoCommerce.contentModule.broadcastChannelFactory', 'virtoCommerce.contentModule.files-draft',
        function ($rootScope,
            $scope,
            validators,
            dialogService,
            contentApi,
            bladeNavigationService,
            dynamicPropertiesApi,
            settings,
            FileUploader,
            dictionaryItemsApi,
            i18n,
            searchApi,
            moment, broadcastChannelFactory, filesDraftService) {

            var extension = 'md';
            var momentFormat = "YYYYMMDDHHmmss";

            var blade = $scope.blade;
            blade.currentLanguage = i18n.getLanguage();
            blade.frontMatterHeaders = 'VirtoCommerce.ContentModule.Core.Model.FrontMatterHeaders'

            blade.dynamicPropertiesTotalCount = 0;
            blade.currentEntity.dynamicProperties = [];
            $scope.searchEnabled = false;
            var channel;

            $scope.validators = validators;
            var contentType = blade.contentType.substr(0, 1).toUpperCase() +
                blade.contentType.substr(1, blade.contentType.length - 1);
            $scope.fileUploader = new FileUploader({
                url: 'api/assets?folderUrl=cms-content/' + contentType + '/' + blade.storeId + '/assets',
                headers: { Accept: 'application/json' },
                autoUpload: true,
                removeAfterUpload: true,
                onBeforeUploadItem: function (fileItem) {
                    blade.isLoading = true;
                },
                onSuccessItem: function (fileItem, response, status, headers) {
                    getDocumentIndex();
                    $scope.$broadcast('filesUploaded', { items: response });
                },
                onErrorItem: function (fileItem, response, status, headers) {
                    bladeNavigationService.setError(
                        fileItem._file.name + ' failed: ' + (response.message ? response.message : status),
                        blade);
                },
                onCompleteAll: function () {
                    blade.isLoading = false;
                }
            });

            blade.editAsMarkdown = true;
            blade.editAsHtml = false;

            var formScope;
            $scope.setForm = function (form) {
                $scope.formScope = formScope = form;
            };

            $scope.isInvalid = function () {
                return formScope !== undefined && formScope.$invalid;
            }

            $scope.copyToClipboard = function (elementId) {
                var text = document.getElementById(elementId);
                text.focus();
                text.select();
                document.execCommand('copy');
            }

            blade.initializeBlade = function () {
                channel = broadcastChannelFactory(blade);
                $scope.hasFrontMatter = blade.isNew || filesDraftService.hasFrontMatter(blade.currentEntity.name);
                if (blade.isNew) {
                    fillMetadata({});
                } else {
                    var request = {
                        contentType: blade.contentType,
                        storeId: blade.storeId,
                        relativeUrl: blade.currentEntity.relativeUrl
                    };
                    var onLoaded = function (data) {
                        fillMetadata(data);
                        updateToolbarCommands();
                    };
                    var onError = function (error) {
                        bladeNavigationService.setError('Error ' + error.status, blade);
                    };

                    if ($scope.hasFrontMatter) {
                        contentApi.getWithMetadata(request, onLoaded, onError);
                    } else {
                        contentApi.get(request, function (results) {
                            onLoaded({ content: results.data });
                        }, onError);
                    }

                    loadSearchIndex();
                }
            };

            function fillMetadata(data) {
                parseName();

                blade.currentEntity.content = data.content || '';
                blade.origEntity = angular.copy(blade.currentEntity);
                blade.hasChanges = blade.currentEntity.hasChanges;
                blade.published = blade.currentEntity.published;

                $scope.metadata = data.metadata;

                getDynamicProperties();
            }

            function parseName() {
                blade.currentEntity.language = undefined;

                var blobName = blade.currentEntity.name || '';

                var blobNameParts = blobName.split('.');
                if (blobNameParts.length > 1) {
                    extension = blobNameParts.pop();
                } else if (!blade.isNew) {
                    extension = '';
                }

                if (blade.languages && blade.languages.length) {
                    var possibleFileLanguage = blobNameParts.length > 1 ? blobNameParts[blobNameParts.length - 1] : '';

                    var language = blade.languages.find(function (lang) {
                        return lang.toLowerCase() === possibleFileLanguage.toLowerCase();
                    });

                    if (language) {
                        blade.currentEntity.language = blobNameParts.pop();
                    }
                }

                blade.currentEntity.pageName = blobNameParts.join('.');
            }

            function getDynamicProperties(take, skip) {
                blade.isLoading = true;

                dynamicPropertiesApi.search({ objectType: 'VirtoCommerce.ContentModule.Core.Model.FrontMatterHeaders', take: take || 200, skip: skip || 0 },
                    function (results) {
                        fillDynamicProperties($scope.metadata, results.results);

                        $scope.dynamicPropertiesTotalCount = results.totalCount;

                        $scope.$broadcast('resetContent', { body: blade.currentEntity.content });
                        $scope.$broadcast('scrollCompleted');

                        blade.isLoading = false;
                    },
                    function (error) { bladeNavigationService.setError('Error ' + error.status, blade); });
            }

            function fillDynamicProperties(metadata, props) {
                _.each(props,
                    function (x) {
                        var metadataRecord = _.findWhere(metadata, { name: x.name });
                        var values = metadataRecord ? metadataRecord.values : [];

                        if (x.isMultilingual && !x.isDictionary) {
                            if (metadataRecord) {
                                values = _.pluck(metadataRecord.values, 'value');
                            } else {
                                values = _.map(x.displayNames, item => ({ locale: item.locale, value: null }));
                            }
                        }

                        x.values = values;
                    });
                if (props) {
                    blade.currentEntity.dynamicProperties = blade.currentEntity.dynamicProperties.concat(props);
                    blade.origEntity.dynamicProperties = blade.origEntity.dynamicProperties.concat(angular.copy(props));
                }
            }

            $scope.scrolled = () => {
                if ($scope.dynamicPropertiesTotalCount > blade.currentEntity.dynamicProperties.length) {
                    getDynamicProperties(200, blade.currentEntity.dynamicProperties.length);
                }
            };

            function getNonDraftName(value) {
                if (value && value.endsWith('-draft')) {
                    return value.slice(0, -6);
                }
                return value;
            }

            $scope.saveChanges = function () {
                blade.isLoading = true;

                var oldRelativeUrl = blade.origEntity && blade.origEntity.relativeUrl;
                var oldName = getNonDraftName(blade.origEntity && blade.origEntity.name);
                var folderUrl = !blade.isNew && oldRelativeUrl ? oldRelativeUrl.replace(/\/[^/]*$/, '') : blade.folderUrl || '';

                blade.currentEntity.name = [blade.currentEntity.pageName, blade.currentEntity.language, extension].filter(x => x).join('.');

                contentApi.saveWithMetadata({
                        contentType: blade.contentType,
                        storeId: blade.storeId,
                        folderUrl: folderUrl
                    },
                    blade.currentEntity,
                    function (result) {
                        blade.isLoading = false;
                        var needRefresh = true;

                        blade.currentEntity = Object.assign(blade.currentEntity, result[0]);
                        parseName();
                        blade.origEntity = angular.copy(blade.currentEntity);
                        blade.hasChanges = blade.currentEntity.hasChanges;
                        blade.published = blade.currentEntity.published;

                        if (blade.isNew) {
                            $scope.bladeClose();
                            blade.parentBlade.refresh();
                            $rootScope.$broadcast("cms-statistics-changed", blade.storeId);
                        } else if (oldName && oldName !== getNonDraftName(blade.currentEntity.name)) {
                            // told by the name: Azure escapes the url of a saved file and of a listed one differently
                            needRefresh = false;
                            contentApi.delete({
                                contentType: blade.contentType,
                                storeId: blade.storeId,
                                urls: [oldRelativeUrl]
                            }, function () {
                                blade.parentBlade.refresh();
                            });
                        }
                        updateToolbarCommands();
                        broadcastChanges({ published: blade.published, hasChanges: true });
                        if (needRefresh) {
                            blade.parentBlade.refresh();
                        }
                    },
                    function (error) { bladeNavigationService.setError('Error ' + error.status, blade); }
                );
            };

            blade.deleteEntry = function () {
                var dialog = {
                    id: "confirmDelete",
                    title: "content.dialogs.page-delete.title",
                    message: "content.dialogs.page-delete.message",
                    callback: function (remove) {
                        if (remove) {
                            blade.isLoading = true;

                            contentApi.delete({
                                contentType: blade.contentType,
                                storeId: blade.storeId,
                                urls: [blade.currentEntity.relativeUrl]
                            },
                                function () {
                                    blade.currentEntity = blade.origEntity;
                                    $scope.bladeClose();
                                    setTimeout(blade.parentBlade.refresh, 1000);
                                });
                        }
                    }
                };
                dialogService.showConfirmationDialog(dialog);
            };

            var toolbarCommands = [];

            var publishCommand = {
                name: "content.commands.publish", icon: 'fa fa-file',
                executeMethod: function () {
                    contentApi.publish({
                        contentType: blade.contentType,
                        storeId: blade.storeId,
                        relativeUrl: blade.currentEntity.relativeUrl
                    }, function () {
                        blade.hasChanges = false;
                        blade.published = true;
                        getDocumentIndex();
                        updateToolbarCommands();
                        broadcastChanges({ published: true, hasChanges: false });
                        blade.parentBlade.refresh();
                    });
                },
                canExecuteMethod: function () { return !isDirty(); }
            };
            var unpublishCommand = {
                name: "content.commands.unpublish", icon: 'fa fa-file-alt',
                executeMethod: function () {
                    contentApi.unpublish({
                        contentType: blade.contentType,
                        storeId: blade.storeId,
                        relativeUrl: blade.currentEntity.relativeUrl
                    }, function () {
                        blade.hasChanges = true;
                        blade.published = false;
                        updateToolbarCommands();
                        broadcastChanges({ published: false, hasChanges: true });
                        blade.parentBlade.refresh();
                    });
                },
                canExecuteMethod: function () { return !isDirty(); }
            };

            if (!blade.isNew) {
                toolbarCommands = [
                    {
                        name: "platform.commands.save",
                        icon: 'fa fa-save',
                        executeMethod: $scope.saveChanges,
                        canExecuteMethod: function () { return isDirty() && formScope && formScope.$valid; },
                        permission: blade.updatePermission
                    },
                    {
                        name: "platform.commands.reset",
                        icon: 'fa fa-undo',
                        executeMethod: function () {
                            angular.copy(blade.origEntity, blade.currentEntity);
                            $scope.$broadcast('resetContent', { body: blade.currentEntity.content });
                        },
                        canExecuteMethod: isDirty,
                        permission: blade.updatePermission
                    },
                    {
                        name: "content.commands.edit-as-markdown",
                        icon: 'fa fa-code',
                        executeMethod: function () {
                            blade.editAsMarkdown = true;
                            blade.editAsHtml = false;
                            $scope.$broadcast('changeEditType', { editAsMarkdown: true, editAsHtml: false });
                        },
                        canExecuteMethod: function () { return !blade.editAsMarkdown; },
                        permission: blade.updatePermission
                    },
                    {
                        name: "content.commands.edit-as-html",
                        icon: 'fa fa-code',
                        executeMethod: function () {
                            blade.editAsHtml = true;
                            blade.editAsMarkdown = false;
                            $scope.$broadcast('changeEditType', { editAsHtml: true, editAsMarkdown: false });
                        },
                        canExecuteMethod: function () { return !blade.editAsHtml; },
                        permission: blade.updatePermission
                    },
                    {
                        name: "content.commands.preview-page",
                        icon: 'fa fa-eye',
                        executeMethod: function () {
                            var showPreview = function () {
                                var storeUrl = blade.storeUrl?.replace(/\/$/, '');
                                if (storeUrl) {
                                    var documentId = filesDraftService.getDocumentId(blade, true);
                                    window.open(`${storeUrl}/designer-preview?pageId=${encodeURIComponent(documentId)}`, '_blank');
                                } else {
                                    var dialog = {
                                        id: "noUrlInStore",
                                        title: "content.dialogs.set-store-url.title",
                                        message: "content.dialogs.set-store-url.message"
                                    };
                                    dialogService.showNotificationDialog(dialog);
                                }
                            };
                            showPreview();
                        },
                        canExecuteMethod: function () { return true; }
                    }
                ];
            }

            toolbarCommands.push(
                {
                    name: "content.commands.manage-metadata", icon: 'fa fa-edit',
                    executeMethod: function () {
                        var newBlade = {
                            id: 'dynamicPropertyList',
                            objectType: 'VirtoCommerce.ContentModule.Core.Model.FrontMatterHeaders',
                            parentRefresh: function (props) { fillDynamicProperties(blade.currentEntity.dynamicProperties, props); },
                            controller: 'platformWebApp.dynamicPropertyListController',
                            template: '$(Platform)/Scripts/app/dynamicProperties/blades/dynamicProperty-list.tpl.html'
                        };
                        bladeNavigationService.showBlade(newBlade, blade);
                    },
                    canExecuteMethod: function () { return true; }
                }
            );

            blade.toolbarCommands = toolbarCommands;

            function isDirty() {
                return !!blade.origEntity && !angular.equals(blade.currentEntity, blade.origEntity) && blade.hasUpdatePermission();
            }

            function canSave() {
                return blade.currentEntity && blade.currentEntity.name && ((isDirty() && !blade.isNew) || (blade.currentEntity.content && blade.isNew));
            }

            // #region Search index

            function addIndexToolbarButton() {
                blade.toolbarCommands.push({
                    name: "content.commands.preview-index",
                    icon: 'fa fa-file-alt',
                    executeMethod: function () {
                        getDocumentIndex(function (data) {
                            var doc = getSearchDocumentInfo();
                            if (!doc) {
                                console.log('Document id error', blade);
                                return;
                            }
                            const searchBlade = {
                                id: 'searchDetails',
                                currentEntityId: doc.documentId,
                                currentEntity: blade.currentEntity,
                                data: $scope.index,
                                indexDate: $scope.indexDate,
                                documentType: doc.documentType,
                                controller: 'virtoCommerce.searchModule.indexDetailController',
                                template: 'Modules/$(VirtoCommerce.Search)/Scripts/blades/index-detail.tpl.html'
                            };

                            bladeNavigationService.showBlade(searchBlade, blade);
                        });
                    },
                    canExecuteMethod: function () { return !!$scope.index; }
                });
            }

            function updateIndexStatus(data, doc) {
                if (!doc || !_.any(data)) {
                    $scope.index = null;
                    return;
                }
                if (_.any(data)) {
                    $scope.index = data[0];
                    $scope.indexDate = moment.utc($scope.index.indexationdate, momentFormat);
                }
            }

            function updateToolbarCommands() {
                $scope.blade.toolbarCommands = blade.toolbarCommands.filter(x => x !== publishCommand && x !== unpublishCommand);
                if ($scope.blade.published && !$scope.blade.hasChanges) {
                    $scope.blade.toolbarCommands.splice(4, 0, unpublishCommand);
                } else {
                    $scope.blade.toolbarCommands.splice(4, 0, publishCommand);
                }
            }

            function getSearchDocumentInfo() {
                var documentId = filesDraftService.getDocumentId(blade);
                if (!documentId) {
                    return null;
                }
                var documentType = 'ContentFile';
                return { documentType: documentType, documentId: documentId };
            }

            function getDocumentIndex(callback) {
                if ($scope.searchEnabled) {
                    var doc = getSearchDocumentInfo();
                    if (!!doc) {
                        searchApi.getDocIndex(doc, function (data) {
                            updateIndexStatus(data, doc);
                            callback && _.any(data) && callback();
                        });
                    } else {
                        updateIndexStatus(null, null);
                    }
                }
            }

            function loadSearchIndex() {
                if (blade.isNew || !blade.currentEntity.published) {
                    return;
                }
                contentApi.indexedSearchEnabled({}, function (data) {
                    $scope.searchEnabled = data.result;
                    getDocumentIndex(addIndexToolbarButton);
                });
            }

            // #endregion

            blade.onClose = function (closeCallback) {
                bladeNavigationService.showConfirmationIfNeeded(isDirty(), canSave(), blade, $scope.saveChanges, closeCallback, "content.dialogs.page-save.title", "content.dialogs.page-save.message");
            };

            // dynamic properties (metadata)
            $scope.editDictionary = function (property) {
                var newBlade = {
                    id: "propertyDictionary",
                    isApiSave: true,
                    currentEntity: property,
                    controller: 'platformWebApp.propertyDictionaryController',
                    template: '$(Platform)/Scripts/app/dynamicProperties/blades/property-dictionary.tpl.html',
                    onChangesConfirmedFn: function () {
                        dictionaryItemsApi.query({ id: property.objectType, propertyId: property.id }, getDictionaryValuesCallback);
                    }
                };
                bladeNavigationService.showBlade(newBlade, blade);
            };

            var getDictionaryValuesCallback;
            $scope.getDictionaryValues = function (property, callback) {
                getDictionaryValuesCallback = callback;
                dictionaryItemsApi.query({ id: property.objectType, propertyId: property.id }, callback);
            };

            //settings.getValues({ id: 'VirtoCommerce.Core.General.Languages' }, function (data) {
            //    $scope.languages = data;
            //});
            $scope.languages = settings.getValues({ id: 'VirtoCommerce.Core.General.Languages' });

            blade.headIcon = 'fa fa-file-o';
            blade.initializeBlade();

            channel.onmessage = function (event) {
                if (event.data.contentType === blade.contentType &&
                    filesDraftService.undraftUrl(blade.currentEntity.relativeUrl) === filesDraftService.undraftUrl(event.data.relativeUrl)) {
                    blade.currentEntity.hasChanges = event.data.hasChanges;
                    blade.currentEntity.published = event.data.published;
                    blade.hasChanges = blade.currentEntity.hasChanges;
                    blade.published = blade.currentEntity.published;
                    updateToolbarCommands();
                    $scope.$apply();
                }
            };

            function broadcastChanges(msg) {
                msg.content = blade.currentEntity.content;
                msg.dynamicProperties = blade.currentEntity.dynamicProperties;
                channel.postMessage(msg);
            }

        }]);
